using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;
using MusashiWms.Api.Services;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class DashboardController : ControllerBase
{
    private readonly WmsDbContext _db;
    private readonly WmsBusinessService _biz;

    public DashboardController(WmsDbContext db, WmsBusinessService biz)
    {
        _db = db;
        _biz = biz;
    }

    [HttpGet("stats")]
    public async Task<IActionResult> Stats([FromQuery] int? warehouse)
    {
        await _biz.RefreshOverdueAsync();
        var today = TimeHelper.LocalDate();

        var assets = _db.Assets.AsQueryable();
        var orders = _db.WorkOrders.AsQueryable();
        var preOrders = _db.WorkOrders.Where(o => o.InventoryItemId.HasValue).AsQueryable();
        var items = _db.InventoryItems.AsQueryable();
        var plans = _db.MaintenancePlans.Where(p => p.IsActive);

        if (warehouse.HasValue && await _db.Warehouses.AnyAsync(w => w.Id == warehouse.Value))
        {
            var wid = warehouse.Value;
            assets = assets.Where(a => a.WarehouseId == wid);
            orders = orders.Where(o => o.WarehouseId == wid);
            preOrders = preOrders.Where(o => o.WarehouseId == wid);
            items = items.Where(i => i.WarehouseId == wid);
            plans = plans.Where(p => p.WarehouseId == wid);
            await _biz.GenerateAlertsAsync(wid);
        }

        var active = orders.Where(o => WorkOrder.ActiveStatuses.Contains(o.Status));
        var activePreOrders = preOrders.Where(o => WorkOrder.ActiveStatuses.Contains(o.Status));
        var reorder = items.Where(i =>
            i.StockRuleEnabled && i.ReorderLevel > 0 && i.Quantity <= i.ReorderLevel);

        return Ok(new
        {
            assets = new
            {
                total = await assets.CountAsync(),
                operational = await assets.CountAsync(a => a.Status == "operational"),
                maintenance = await assets.CountAsync(a => a.Status == "maintenance"),
                offline = await assets.CountAsync(a => a.Status == "offline"),
            },
            work_orders = new
            {
                active = await active.CountAsync(),
                overdue = await orders.CountAsync(o => o.Status == "overdue"),
                due_today = await active.CountAsync(o => o.DueDate == today),
                completed = await orders.CountAsync(o => o.Status == "completed"),
                high_priority = await active.CountAsync(o => o.Priority == "high"),
            },
            pre_orders = new
            {
                active = await activePreOrders.CountAsync(),
                overdue = await preOrders.CountAsync(o => o.Status == "overdue"),
                due_today = await activePreOrders.CountAsync(o => o.DueDate == today),
                completed = await preOrders.CountAsync(o => o.Status == "completed"),
                high_priority = await activePreOrders.CountAsync(o => o.Priority == "high"),
            },
            inventory = new
            {
                total_items = await items.CountAsync(),
                below_min = await items.CountAsync(i => i.MinStock > 0 && i.Quantity <= i.MinStock),
                above_max = await items.CountAsync(i => i.MaxStock > 0 && i.Quantity > i.MaxStock),
                reorder_alerts = await reorder.CountAsync(),
                reorder_quantity = await reorder.SumAsync(i => (int?)i.ReorderQuantity) ?? 0,
            },
            maintenance = new
            {
                upcoming_7_days = await plans.CountAsync(p => p.NextDate <= today.AddDays(7)),
            }
        });
    }

    private sealed class ActivityBucket
    {
        public string Label { get; set; } = string.Empty;
        public int Submitted { get; set; }
        public int Completed { get; set; }
    }

    [HttpGet("activity")]
    public async Task<IActionResult> Activity([FromQuery] string period = "weekly", [FromQuery] int? warehouse = null)
    {
        await _biz.RefreshOverdueAsync();
        var today = TimeHelper.LocalDate();
        var orders = _db.WorkOrders.Where(o => o.InventoryItemId.HasValue).AsQueryable();
        if (warehouse.HasValue && await _db.Warehouses.AnyAsync(w => w.Id == warehouse.Value))
            orders = orders.Where(o => o.WarehouseId == warehouse.Value);

        var buckets = new Dictionary<string, ActivityBucket>();
        var orderKeys = new List<string>();
        Func<DateOnly, string?> keyFor;

        if (period == "yearly")
        {
            string[] months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
            for (int m = 1; m <= 12; m++)
            {
                var k = $"{today.Year}-{m}";
                orderKeys.Add(k);
                buckets[k] = new ActivityBucket { Label = months[m - 1] };
            }
            keyFor = d => d.Year == today.Year ? $"{d.Year}-{d.Month}" : null;
        }
        else if (period == "monthly")
        {
            var start = today.AddDays(-29);
            for (int i = 0; i < 6; i++)
            {
                var s = start.AddDays(i * 5);
                var k = i.ToString();
                orderKeys.Add(k);
                buckets[k] = new ActivityBucket { Label = $"{s.ToString("MMM", CultureInfo.InvariantCulture)} {s.Day}" };
            }
            keyFor = d =>
            {
                var offset = d.DayNumber - start.DayNumber;
                return offset is >= 0 and < 30 ? (offset / 5).ToString() : null;
            };
        }
        else
        {
            var start = today.AddDays(-6);
            for (int i = 0; i < 7; i++)
            {
                var d = start.AddDays(i);
                var k = d.ToString("yyyy-MM-dd");
                orderKeys.Add(k);
                buckets[k] = new ActivityBucket { Label = $"{d.ToString("ddd", CultureInfo.InvariantCulture)} {d.Day}" };
            }
            keyFor = d =>
            {
                var offset = d.DayNumber - start.DayNumber;
                return offset is >= 0 and <= 6 ? d.ToString("yyyy-MM-dd") : null;
            };
        }

        var dates = await orders.Select(o => new { o.CreatedAt, o.CompletedAt }).ToListAsync();
        foreach (var row in dates)
        {
            var ck = keyFor(DateOnly.FromDateTime(TimeHelper.ToLocal(row.CreatedAt)));
            if (ck is not null && buckets.TryGetValue(ck, out var cb))
                cb.Submitted++;

            if (row.CompletedAt.HasValue)
            {
                var dk = keyFor(DateOnly.FromDateTime(TimeHelper.ToLocal(row.CompletedAt.Value)));
                if (dk is not null && buckets.TryGetValue(dk, out var dbBucket))
                    dbBucket.Completed++;
            }
        }

        return Ok(new
        {
            period,
            data = orderKeys.Select(k => new { label = buckets[k].Label, submitted = buckets[k].Submitted, completed = buckets[k].Completed }).ToList()
        });
    }
}
