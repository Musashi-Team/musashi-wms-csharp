using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;
using MusashiWms.Api.Services;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/maintenance/plans")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.MaintenanceSupervisor)]
public class MaintenancePlansController : ControllerBase
{
    private readonly WmsDbContext _db;
    private readonly WmsBusinessService _biz;

    public MaintenancePlansController(WmsDbContext db, WmsBusinessService biz)
    {
        _db = db;
        _biz = biz;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery(Name = "plan_type")] string? planType,
        [FromQuery] string? frequency,
        [FromQuery] int? warehouse,
        [FromQuery] int? asset,
        [FromQuery(Name = "assigned_to")] int? assignedTo,
        [FromQuery(Name = "is_active")] bool? isActive,
        [FromQuery] string? search,
        [FromQuery] string? ordering)
    {
        var q = _db.MaintenancePlans
            .Include(p => p.Asset)
            .Include(p => p.Warehouse)
            .Include(p => p.AssignedTo)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(planType)) q = q.Where(p => p.PlanType == planType);
        if (!string.IsNullOrWhiteSpace(frequency)) q = q.Where(p => p.Frequency == frequency);
        if (warehouse.HasValue) q = q.Where(p => p.WarehouseId == warehouse.Value);
        if (asset.HasValue) q = q.Where(p => p.AssetId == asset.Value);
        if (assignedTo.HasValue) q = q.Where(p => p.AssignedToId == assignedTo.Value);
        if (isActive.HasValue) q = q.Where(p => p.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(p => p.Title.ToLower().Contains(s)
                || (p.Asset != null && (p.Asset.Name.ToLower().Contains(s) || p.Asset.AssetId.ToLower().Contains(s))));
        }

        q = ordering switch
        {
            "-next_date" => q.OrderByDescending(p => p.NextDate),
            "title" => q.OrderBy(p => p.Title),
            "-title" => q.OrderByDescending(p => p.Title),
            "created_at" => q.OrderBy(p => p.CreatedAt),
            "-created_at" => q.OrderByDescending(p => p.CreatedAt),
            _ => q.OrderBy(p => p.NextDate).ThenBy(p => p.Id)
        };

        var projected = q.Select(p => DtoMapper.ToDto(p, null));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var p = await _db.MaintenancePlans.Include(x => x.Asset).Include(x => x.Warehouse).Include(x => x.AssignedTo)
            .FirstOrDefaultAsync(x => x.Id == id);
        return p is null ? NotFound() : Ok(DtoMapper.ToDto(p, null));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] MaintenancePlanWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Title) || !req.Warehouse.HasValue || !req.NextDate.HasValue)
            return BadRequest(new { detail = "Title, warehouse, dan next_date wajib diisi." });

        if (req.Asset.HasValue)
        {
            var a = await _db.Assets.FindAsync(req.Asset.Value);
            if (a is null || a.WarehouseId != req.Warehouse.Value)
                return BadRequest(new { asset = "Aset bukan milik warehouse yang dipilih." });
        }

        var plan = new MaintenancePlan
        {
            Title = req.Title.Trim(),
            PlanType = string.IsNullOrWhiteSpace(req.PlanType) ? "preventive" : req.PlanType,
            AssetId = req.Asset,
            WarehouseId = req.Warehouse.Value,
            Frequency = string.IsNullOrWhiteSpace(req.Frequency) ? "monthly" : req.Frequency,
            NextDate = req.NextDate.Value,
            Priority = string.IsNullOrWhiteSpace(req.Priority) ? "medium" : req.Priority,
            AssignedToId = req.AssignedTo,
            ReminderDays = req.ReminderDays ?? 3,
            Description = req.Description ?? string.Empty,
            IsActive = req.IsActive ?? true,
            CreatedAt = DateTime.UtcNow
        };
        _db.MaintenancePlans.Add(plan);
        await _db.SaveChangesAsync();
        await _db.Entry(plan).Reference(x => x.Asset).LoadAsync();
        await _db.Entry(plan).Reference(x => x.Warehouse).LoadAsync();
        await _db.Entry(plan).Reference(x => x.AssignedTo).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(plan, null));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] MaintenancePlanWriteRequest req)
    {
        var plan = await _db.MaintenancePlans.Include(x => x.Asset).Include(x => x.Warehouse).Include(x => x.AssignedTo)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (plan is null) return NotFound();

        var whId = req.Warehouse ?? plan.WarehouseId;
        var assetId = req.Asset.HasValue || HttpMethods.IsPut(Request.Method) ? req.Asset : plan.AssetId;
        if (assetId.HasValue)
        {
            var a = await _db.Assets.FindAsync(assetId.Value);
            if (a is null || a.WarehouseId != whId)
                return BadRequest(new { asset = "Aset bukan milik warehouse yang dipilih." });
        }

        if (req.Title is not null) plan.Title = req.Title.Trim();
        if (req.PlanType is not null) plan.PlanType = req.PlanType;
        plan.AssetId = assetId;
        plan.WarehouseId = whId;
        if (req.Frequency is not null) plan.Frequency = req.Frequency;
        if (req.NextDate.HasValue) plan.NextDate = req.NextDate.Value;
        if (req.Priority is not null) plan.Priority = req.Priority;
        if (req.AssignedTo.HasValue || HttpMethods.IsPut(Request.Method)) plan.AssignedToId = req.AssignedTo;
        if (req.ReminderDays.HasValue) plan.ReminderDays = req.ReminderDays.Value;
        if (req.Description is not null) plan.Description = req.Description;
        if (req.IsActive.HasValue) plan.IsActive = req.IsActive.Value;

        await _db.SaveChangesAsync();
        await _db.Entry(plan).Reference(x => x.Asset).LoadAsync();
        await _db.Entry(plan).Reference(x => x.Warehouse).LoadAsync();
        await _db.Entry(plan).Reference(x => x.AssignedTo).LoadAsync();
        return Ok(DtoMapper.ToDto(plan, null));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var plan = await _db.MaintenancePlans.FindAsync(id);
        if (plan is null) return NotFound();
        _db.MaintenancePlans.Remove(plan);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("calendar")]
    public async Task<IActionResult> Calendar([FromQuery] string? month, [FromQuery] int? warehouse)
    {
        var today = TimeHelper.LocalDate();
        int year = today.Year, m = today.Month;
        if (!string.IsNullOrWhiteSpace(month))
        {
            var parts = month.Split('-');
            if (parts.Length != 2 || !int.TryParse(parts[0], out year) || !int.TryParse(parts[1], out m) || m < 1 || m > 12)
                return BadRequest(new { month = "Gunakan format YYYY-MM." });
        }
        var start = new DateOnly(year, m, 1);
        var end = new DateOnly(year, m, DateTime.DaysInMonth(year, m));

        var plansQ = _db.MaintenancePlans.Include(p => p.Asset).Where(p => p.IsActive);
        if (warehouse.HasValue) plansQ = plansQ.Where(p => p.WarehouseId == warehouse.Value);
        var plans = await plansQ.ToListAsync();

        var events = new List<(DateOnly Date, object Payload)>();
        foreach (var plan in plans)
        {
            DateOnly? cur = plan.NextDate;
            int guard = 0;
            while (cur.HasValue && cur.Value <= end && guard < 400)
            {
                if (cur.Value >= start)
                {
                    events.Add((cur.Value, new
                    {
                        date = cur.Value,
                        kind = "plan",
                        id = plan.Id,
                        title = plan.Title,
                        type = plan.PlanType,
                        asset = plan.Asset?.Name
                    }));
                }
                cur = MaintenancePlan.AdvanceDate(cur.Value, plan.Frequency);
                guard++;
            }
        }

        var ordersQ = _db.WorkOrders.Include(w => w.Asset)
            .Where(w => w.DueDate >= start && w.DueDate <= end && w.Status != "cancelled");
        if (warehouse.HasValue) ordersQ = ordersQ.Where(w => w.WarehouseId == warehouse.Value);
        foreach (var wo in await ordersQ.ToListAsync())
        {
            events.Add((wo.DueDate, new
            {
                date = wo.DueDate,
                kind = "work_order",
                id = wo.Id,
                title = $"{wo.WoNumber} {wo.Title}",
                type = wo.Status,
                asset = wo.Asset?.Name
            }));
        }

        return Ok(new
        {
            month = $"{year:D4}-{m:D2}",
            events = events.OrderBy(e => e.Date).Select(e => e.Payload).ToList()
        });
    }

    [HttpGet("reminders")]
    public async Task<IActionResult> Reminders([FromQuery] int? warehouse)
    {
        var today = TimeHelper.LocalDate();
        var q = _db.MaintenancePlans.Include(p => p.Asset).Include(p => p.Warehouse).Include(p => p.AssignedTo)
            .Where(p => p.IsActive);
        if (warehouse.HasValue) q = q.Where(p => p.WarehouseId == warehouse.Value);

        var list = await q.OrderBy(p => p.NextDate).ThenBy(p => p.Id).ToListAsync();
        var due = list.Where(p => p.NextDate.AddDays(-p.ReminderDays) <= today)
            .Select(p => DtoMapper.ToDto(p, p.NextDate.DayNumber - today.DayNumber))
            .ToList();
        return Ok(due);
    }

    [HttpPost("{id:int}/generate-work-order")]
    public async Task<IActionResult> GenerateWorkOrder(int id)
    {
        var plan = await _db.MaintenancePlans.Include(p => p.Asset).Include(p => p.Warehouse).Include(p => p.AssignedTo)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (plan is null) return NotFound();

        var allWoNums = await _db.WorkOrders.Select(w => w.WoNumber).ToListAsync();
        var maxNum = allWoNums
            .Select(n => n.Length > 3 && int.TryParse(n[3..], out var v) ? v : 0)
            .DefaultIfEmpty(1000)
            .Max();

        var wo = new WorkOrder
        {
            WoNumber = $"WO-{maxNum + 1}",
            Title = plan.Title,
            Description = plan.Description,
            AssetId = plan.AssetId,
            WarehouseId = plan.WarehouseId,
            ZoneId = plan.Asset?.ZoneId,
            WoType = plan.PlanType,
            Priority = plan.Priority,
            Status = "scheduled",
            DueDate = plan.NextDate,
            AssignedToId = plan.AssignedToId,
            CreatedById = ControllerHelper.GetUserId(User),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.WorkOrders.Add(wo);
        await _db.SaveChangesAsync();

        await _biz.LogWorkOrderEventAsync(wo.Id, ControllerHelper.GetUserId(User), "created", $"Dibuat dari maintenance plan #{plan.Id}");

        var nxt = MaintenancePlan.AdvanceDate(plan.NextDate, plan.Frequency);
        plan.LastDate = plan.NextDate;
        if (nxt.HasValue)
            plan.NextDate = nxt.Value;
        else
            plan.IsActive = false;

        await _db.SaveChangesAsync();
        return Ok(new { work_order = wo.Id, wo_number = wo.WoNumber, plan = DtoMapper.ToDto(plan, null) });
    }

    [HttpPost("{id:int}/complete")]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.MaintenanceSupervisor, Roles.Technician)]
    public async Task<IActionResult> Complete(int id, [FromBody] Dictionary<string, string?>? body)
    {
        var plan = await _db.MaintenancePlans.Include(p => p.Asset).Include(p => p.Warehouse).Include(p => p.AssignedTo)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (plan is null) return NotFound();
        if (!plan.AssetId.HasValue)
            return BadRequest(new { detail = "Plan tanpa aset tidak dapat dicatat ke riwayat aset." });

        var today = TimeHelper.LocalDate();
        var notes = body is not null && body.TryGetValue("notes", out var n) && !string.IsNullOrWhiteSpace(n) ? n : plan.Title;

        _db.MaintenanceHistories.Add(new MaintenanceHistory
        {
            AssetId = plan.AssetId.Value,
            PlanId = plan.Id,
            MaintenanceType = plan.PlanType,
            PerformedById = ControllerHelper.GetUserId(User),
            PerformedAt = today,
            Notes = notes,
            CreatedAt = DateTime.UtcNow
        });

        var nxt = MaintenancePlan.AdvanceDate(plan.NextDate, plan.Frequency);
        plan.LastDate = today;
        if (nxt.HasValue)
            plan.NextDate = nxt.Value;
        else
            plan.IsActive = false;

        await _db.SaveChangesAsync();
        return Ok(DtoMapper.ToDto(plan, null));
    }
}

[ApiController]
[Route("api/maintenance/histories")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.MaintenanceSupervisor, Roles.Technician)]
public class MaintenanceHistoriesController : ControllerBase
{
    private readonly WmsDbContext _db;

    public MaintenanceHistoriesController(WmsDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? asset,
        [FromQuery(Name = "maintenance_type")] string? maintenanceType,
        [FromQuery(Name = "asset__warehouse")] int? assetWarehouse,
        [FromQuery] string? search,
        [FromQuery] string? ordering)
    {
        var q = _db.MaintenanceHistories
            .Include(h => h.Asset)
            .Include(h => h.PerformedBy)
            .Include(h => h.WorkOrder)
            .AsQueryable();

        if (asset.HasValue) q = q.Where(h => h.AssetId == asset.Value);
        if (!string.IsNullOrWhiteSpace(maintenanceType)) q = q.Where(h => h.MaintenanceType == maintenanceType);
        if (assetWarehouse.HasValue) q = q.Where(h => h.Asset.WarehouseId == assetWarehouse.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(h => h.Asset.Name.ToLower().Contains(s)
                || h.Asset.AssetId.ToLower().Contains(s)
                || h.Notes.ToLower().Contains(s));
        }

        q = ordering == "performed_at"
            ? q.OrderBy(h => h.PerformedAt).ThenBy(h => h.Id)
            : q.OrderByDescending(h => h.PerformedAt).ThenByDescending(h => h.Id);

        var projected = q.Select(h => DtoMapper.ToDto(h));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var h = await _db.MaintenanceHistories.Include(x => x.Asset).Include(x => x.PerformedBy).Include(x => x.WorkOrder)
            .FirstOrDefaultAsync(x => x.Id == id);
        return h is null ? NotFound() : Ok(DtoMapper.ToDto(h));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] MaintenanceHistoryCreateRequest req)
    {
        if (!await _db.Assets.AnyAsync(a => a.Id == req.Asset))
            return BadRequest(new { asset = "Aset tidak ditemukan." });

        var h = new MaintenanceHistory
        {
            AssetId = req.Asset,
            PlanId = req.Plan,
            WorkOrderId = req.WorkOrder,
            MaintenanceType = string.IsNullOrWhiteSpace(req.MaintenanceType) ? "preventive" : req.MaintenanceType,
            PerformedById = req.PerformedBy ?? ControllerHelper.GetUserId(User),
            PerformedAt = req.PerformedAt ?? TimeHelper.LocalDate(),
            Notes = req.Notes ?? string.Empty,
            CreatedAt = DateTime.UtcNow
        };
        _db.MaintenanceHistories.Add(h);
        await _db.SaveChangesAsync();
        await _db.Entry(h).Reference(x => x.Asset).LoadAsync();
        await _db.Entry(h).Reference(x => x.PerformedBy).LoadAsync();
        await _db.Entry(h).Reference(x => x.WorkOrder).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(h));
    }
}
