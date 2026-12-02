using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Services;

public class WmsBusinessService
{
    private readonly WmsDbContext _db;

    public WmsBusinessService(WmsDbContext db)
    {
        _db = db;
    }

    public async Task<int> RefreshOverdueAsync()
    {
        var today = TimeHelper.LocalDate();
        var active = await _db.WorkOrders
            .Where(w => (w.Status == "open" || w.Status == "scheduled" || w.Status == "in_progress") && w.DueDate < today)
            .ToListAsync();

        if (active.Count == 0) return 0;
        foreach (var wo in active)
            wo.Status = "overdue";

        await _db.SaveChangesAsync();
        return active.Count;
    }

    public async Task LogWorkOrderEventAsync(int workOrderId, int? userId, string action, string detail = "")
    {
        _db.WorkOrderLogs.Add(new WorkOrderLog
        {
            WorkOrderId = workOrderId,
            UserId = userId,
            Action = action,
            Detail = detail,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }

    public async Task GenerateAlertsAsync(int warehouseId)
    {
        var today = TimeHelper.LocalDate();

        async Task OncePerDay(string title, string message, string level)
        {
            var recent = await _db.Notifications
                .Where(n => n.WarehouseId == warehouseId && n.Title == title)
                .Select(n => n.CreatedAt)
                .ToListAsync();

            if (recent.Any(dt => DateOnly.FromDateTime(TimeHelper.ToLocal(dt)) == today))
                return;

            _db.Notifications.Add(new Notification
            {
                WarehouseId = warehouseId,
                Title = title,
                Message = message,
                Level = level,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
        }

        var offline = await _db.Assets.CountAsync(a => a.WarehouseId == warehouseId && a.Status == "offline");
        if (offline > 0)
            await OncePerDay($"{offline} aset offline", "Periksa aset yang sedang offline.", "danger");

        var overdue = await _db.WorkOrders.CountAsync(w => w.WarehouseId == warehouseId && w.Status == "overdue");
        if (overdue > 0)
            await OncePerDay($"{overdue} work order overdue", "Segera tindak lanjuti pekerjaan yang terlambat.", "danger");

        var lowItems = await _db.InventoryItems
            .Where(i => i.WarehouseId == warehouseId && i.StockRuleEnabled && i.ReorderLevel > 0 && i.Quantity <= i.ReorderLevel)
            .ToListAsync();
        foreach (var item in lowItems)
        {
            var key = $"reorder:{warehouseId}:{item.Id}";
            var existing = await _db.Notifications
                .Where(n => n.DedupKey == key)
                .OrderByDescending(n => n.CreatedAt)
                .FirstOrDefaultAsync();
            if (existing is null || (existing.IsDeleted && !existing.IsDismissed))
            {
                _db.Notifications.Add(new Notification
                {
                    WarehouseId = warehouseId,
                    Title = "Reorder Level",
                    Message = $"{item.Name} ({item.Sku}) mencapai reorder level. Stok tersedia: {item.Quantity}.",
                    Level = "warning",
                    IsRead = false,
                    RelatedEntityType = "inventory_item",
                    RelatedEntityId = item.Id,
                    TargetUrl = "/inventory",
                    DedupKey = key,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        var lowIds = lowItems.Select(i => i.Id).ToHashSet();
        var activeReorderNotifications = await _db.Notifications
            .Where(n => n.WarehouseId == warehouseId
                && n.DedupKey != null
                && n.DedupKey.StartsWith($"reorder:{warehouseId}:")
                && !n.IsDeleted)
            .ToListAsync();
        foreach (var notification in activeReorderNotifications)
        {
            var itemIdText = notification.DedupKey!.Split(':').LastOrDefault();
            if (int.TryParse(itemIdText, out var itemId) && !lowIds.Contains(itemId))
                notification.IsDeleted = true;
        }

        var soonLimit = today.AddDays(3);
        var soon = await _db.MaintenancePlans.CountAsync(p => p.WarehouseId == warehouseId && p.IsActive && p.NextDate <= soonLimit);
        if (soon > 0)
            await OncePerDay($"{soon} maintenance akan jatuh tempo", "Jadwal maintenance dalam 3 hari ke depan.", "info");

        await _db.SaveChangesAsync();
    }
}
