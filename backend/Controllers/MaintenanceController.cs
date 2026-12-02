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
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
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
        [FromQuery] string? factory,
        [FromQuery(Name = "execution_status")] string? executionStatus,
        [FromQuery] string? search,
        [FromQuery] string? ordering)
    {
        var q = _db.MaintenancePlans
            .Include(p => p.Asset)
            .Include(p => p.Warehouse)
            .Include(p => p.AssignedTo)
            .Include(p => p.Materials).ThenInclude(m => m.InventoryItem)
            .Include(p => p.Materials).ThenInclude(m => m.PurchaseRequests)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(planType)) q = q.Where(p => p.PlanType == planType);
        if (!string.IsNullOrWhiteSpace(frequency)) q = q.Where(p => p.Frequency == frequency);
        if (warehouse.HasValue) q = q.Where(p => p.WarehouseId == warehouse.Value);
        if (asset.HasValue) q = q.Where(p => p.AssetId == asset.Value);
        if (assignedTo.HasValue) q = q.Where(p => p.AssignedToId == assignedTo.Value);
        if (isActive.HasValue) q = q.Where(p => p.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(factory)) q = q.Where(p => p.Factory == factory);
        if (!string.IsNullOrWhiteSpace(executionStatus)) q = q.Where(p => p.ExecutionStatus == executionStatus);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(p => p.Title.ToLower().Contains(s)
                || p.MachineNumber.ToLower().Contains(s)
                || p.MachineName.ToLower().Contains(s)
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
            .Include(x => x.Materials).ThenInclude(m => m.InventoryItem)
            .Include(x => x.Materials).ThenInclude(m => m.PurchaseRequests)
            .FirstOrDefaultAsync(x => x.Id == id);
        return p is null ? NotFound() : Ok(DtoMapper.ToDto(p, null));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] MaintenancePlanWriteRequest req)
    {
        var userId = ControllerHelper.GetUserId(User);
        var role = User.FindFirst("role")?.Value;
        if (role != Roles.WarehouseStaff)
            return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Hanya Staff Warehouse yang dapat membuat Maintenance Plan." });

        if (string.IsNullOrWhiteSpace(req.Title)
            || string.IsNullOrWhiteSpace(req.MachineNumber)
            || string.IsNullOrWhiteSpace(req.MachineName)
            || !req.Warehouse.HasValue
            || !req.NextDate.HasValue)
            return BadRequest(new { detail = "Title, No. Mesin, Nama Mesin, warehouse, dan jadwal wajib diisi." });

        if (req.Asset.HasValue)
        {
            var a = await _db.Assets.FindAsync(req.Asset.Value);
            if (a is null || a.WarehouseId != req.Warehouse.Value)
                return BadRequest(new { asset = "Aset bukan milik warehouse yang dipilih." });
        }

        var allowedFactories = new[] { "Factory 1", "Factory 2", "Factory 3" };
        var factory = string.IsNullOrWhiteSpace(req.Factory) ? "Factory 1" : req.Factory.Trim();
        if (!allowedFactories.Contains(factory, StringComparer.OrdinalIgnoreCase))
            return BadRequest(new { factory = "Factory harus Factory 1, Factory 2, atau Factory 3." });

        var materialValidation = await ValidateMaterialsAsync(req.Warehouse.Value, req.Materials);
        if (materialValidation.Error is not null)
            return BadRequest(materialValidation.Error);

        var plan = new MaintenancePlan
        {
            Title = req.Title.Trim(),
            MachineNumber = req.MachineNumber?.Trim() ?? string.Empty,
            MachineName = req.MachineName?.Trim() ?? string.Empty,
            Factory = factory,
            ExecutionStatus = NormalizeExecutionStatus(req.ExecutionStatus),
            PlanType = string.IsNullOrWhiteSpace(req.PlanType) ? "preventive" : req.PlanType,
            AssetId = req.Asset,
            WarehouseId = req.Warehouse.Value,
            Frequency = string.IsNullOrWhiteSpace(req.Frequency) ? "monthly" : req.Frequency,
            NextDate = req.NextDate.Value,
            Priority = string.IsNullOrWhiteSpace(req.Priority) ? "medium" : req.Priority,
            AssignedToId = req.AssignedTo,
            ReminderDays = req.ReminderDays ?? 3,
            ScheduledAt = req.ScheduledAt ?? req.NextDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            Description = req.Description ?? string.Empty,
            IsActive = req.IsActive ?? true,
            CreatedAt = DateTime.UtcNow
        };
        _db.MaintenancePlans.Add(plan);
        await _db.SaveChangesAsync();
        await AddMaterialsAsync(plan.Id, materialValidation.Items, userId);
        await _db.SaveChangesAsync();
        await AddMaintenanceNotificationAsync(
            plan,
            $"Maintenance baru: {plan.Title}",
            $"Mesin {plan.MachineName} ({plan.MachineNumber}) dijadwalkan di {plan.Factory}.",
            "maintenance_created");
        await _db.Entry(plan).Reference(x => x.Asset).LoadAsync();
        await _db.Entry(plan).Reference(x => x.Warehouse).LoadAsync();
        await _db.Entry(plan).Reference(x => x.AssignedTo).LoadAsync();
        await _db.Entry(plan).Collection(x => x.Materials).Query().Include(m => m.InventoryItem).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(plan, null));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] MaintenancePlanWriteRequest req)
    {
        var role = User.FindFirst("role")?.Value;
        if (role != Roles.WarehouseStaff)
            return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Hanya Staff Warehouse yang dapat mengubah Maintenance Plan." });

        var plan = await _db.MaintenancePlans.Include(x => x.Asset).Include(x => x.Warehouse).Include(x => x.AssignedTo)
            .Include(x => x.Materials)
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

        if (!string.IsNullOrWhiteSpace(req.Factory))
        {
            var allowedFactories = new[] { "Factory 1", "Factory 2", "Factory 3" };
            if (!allowedFactories.Contains(req.Factory.Trim(), StringComparer.OrdinalIgnoreCase))
                return BadRequest(new { factory = "Factory harus Factory 1, Factory 2, atau Factory 3." });
        }

        if (req.Title is not null) plan.Title = req.Title.Trim();
        if (req.MachineNumber is not null) plan.MachineNumber = req.MachineNumber.Trim();
        if (req.MachineName is not null) plan.MachineName = req.MachineName.Trim();
        if (req.Factory is not null) plan.Factory = req.Factory.Trim();
        if (req.ExecutionStatus is not null) plan.ExecutionStatus = NormalizeExecutionStatus(req.ExecutionStatus);
        if (req.PlanType is not null) plan.PlanType = req.PlanType;
        plan.AssetId = assetId;
        plan.WarehouseId = whId;
        if (req.Frequency is not null) plan.Frequency = req.Frequency;
        if (req.NextDate.HasValue) plan.NextDate = req.NextDate.Value;
        if (req.ScheduledAt.HasValue) plan.ScheduledAt = req.ScheduledAt.Value;
        else if (req.NextDate.HasValue) plan.ScheduledAt = req.NextDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        if (req.Priority is not null) plan.Priority = req.Priority;
        if (req.AssignedTo.HasValue || HttpMethods.IsPut(Request.Method)) plan.AssignedToId = req.AssignedTo;
        if (req.ReminderDays.HasValue) plan.ReminderDays = req.ReminderDays.Value;
        if (req.Description is not null) plan.Description = req.Description;
        if (req.IsActive.HasValue) plan.IsActive = req.IsActive.Value;

        if (req.Materials is not null)
        {
            var materialValidation = await ValidateMaterialsAsync(plan.WarehouseId, req.Materials);
            if (materialValidation.Error is not null)
                return BadRequest(materialValidation.Error);
            await ReverseAllocatedMaterialsAsync(plan.Id, ControllerHelper.GetUserId(User));
            _db.MaintenancePlanMaterials.RemoveRange(plan.Materials);
            await _db.SaveChangesAsync();
            await AddMaterialsAsync(plan.Id, materialValidation.Items, ControllerHelper.GetUserId(User));
        }

        await _db.SaveChangesAsync();
        await _db.Entry(plan).Reference(x => x.Asset).LoadAsync();
        await _db.Entry(plan).Reference(x => x.Warehouse).LoadAsync();
        await _db.Entry(plan).Reference(x => x.AssignedTo).LoadAsync();
        await _db.Entry(plan).Collection(x => x.Materials).Query().Include(m => m.InventoryItem).LoadAsync();
        return Ok(DtoMapper.ToDto(plan, null));
    }

    [HttpPost("{id:int}/materials/{materialId:int}/request-pr")]
    public async Task<IActionResult> RequestPurchaseRequisition(
        int id,
        int materialId,
        [FromBody] MaintenancePrRequestRequest? request)
    {
        var role = User.FindFirst("role")?.Value;
        if (role != Roles.WarehouseStaff)
            return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Hanya Staff Warehouse yang dapat mengajukan PR." });

        var plan = await _db.MaintenancePlans.FirstOrDefaultAsync(p => p.Id == id);
        if (plan is null) return NotFound();
        var material = await _db.MaintenancePlanMaterials
            .Include(m => m.InventoryItem)
            .FirstOrDefaultAsync(m => m.Id == materialId && m.PlanId == id);
        if (material is null) return NotFound();

        var shortage = material.QuantityRequired - material.AllocatedQuantity - material.ReceivedQuantity;
        if (shortage <= 0)
            return Conflict(new { detail = "Material sudah terpenuhi dan tidak memerlukan PR." });

        await using var tx = await _db.Database.BeginTransactionAsync();
        var activePr = await _db.PurchaseRequests.AnyAsync(p =>
            p.MaintenancePlanMaterialId == material.Id
            && p.Status != WorkflowStatuses.Rejected
            && p.Status != WorkflowStatuses.Received);
        if (activePr)
            return Conflict(new { detail = "Material ini sudah memiliki PR yang aktif." });

        var now = DateTime.UtcNow;
        var pr = new PurchaseRequest
        {
            RequestNumber = $"PR-MT-{id}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            RequestType = "maintenance",
            MaintenancePlanId = plan.Id,
            MaintenancePlanMaterialId = material.Id,
            RequestedById = ControllerHelper.GetUserId(User),
            WarehouseId = plan.WarehouseId,
            ItemId = material.InventoryItemId,
            ItemName = material.InventoryItem.Name,
            ItemSku = material.InventoryItem.Sku,
            Unit = material.InventoryItem.Unit,
            RequestedQuantity = shortage,
            AvailableQuantity = material.AllocatedQuantity,
            ShortageQuantity = shortage,
            SupplierName = string.Empty,
            SupplierEmail = string.Empty,
            Reason = request?.Reason?.Trim()
                ?? $"Kekurangan material Maintenance Plan {plan.Title}.",
            Notes = $"Referensi Maintenance Plan #{plan.Id}; kekurangan {shortage} {material.InventoryItem.Unit}.",
            Status = WorkflowStatuses.PendingApproval,
            CreatedAt = now,
            UpdatedAt = now
        };
        pr.Lines.Add(new PurchaseRequestLine
        {
            ItemId = material.InventoryItemId,
            ItemName = material.InventoryItem.Name,
            ItemSku = material.InventoryItem.Sku,
            Category = material.InventoryItem.Category,
            Unit = material.InventoryItem.Unit,
            CurrentStock = material.InventoryItem.Quantity,
            RequestedQuantity = shortage,
            SupplierName = string.Empty,
            SupplierEmail = string.Empty
        });
        _db.PurchaseRequests.Add(pr);
        material.MaterialStatus = "pr_requested";
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _db.SaveChangesAsync();
        await AddMaintenanceNotificationAsync(
            plan,
            $"PR diajukan: {pr.RequestNumber}",
            $"Material {material.InventoryItem.Name}, kekurangan {shortage} {material.InventoryItem.Unit}.",
            $"maintenance_pr_{pr.Id}");
        await _db.Entry(pr).ReloadAsync();
        return Ok(new
        {
            pr_id = pr.Id,
            pr_number = pr.RequestNumber,
            shortage = shortage,
            maintenance_plan_id = plan.Id
        });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var role = User.FindFirst("role")?.Value;
        if (role != Roles.WarehouseStaff)
            return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Hanya Staff Warehouse yang dapat menghapus Maintenance Plan." });
        await using var tx = await _db.Database.BeginTransactionAsync();
        var planMaterials = await _db.MaintenancePlanMaterials
            .Include(m => m.InventoryItem)
            .Where(m => m.PlanId == id)
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var material in planMaterials.Where(m => m.AllocatedQuantity > m.ReceivedQuantity))
        {
            var reversal = material.AllocatedQuantity - material.ReceivedQuantity;
            material.InventoryItem.Quantity += reversal;
            material.InventoryItem.UpdatedAt = now;
            _db.StockMovements.Add(new StockMovement
            {
                ItemId = material.InventoryItemId,
                MovementType = "in",
                Quantity = reversal,
                Change = reversal,
                BalanceAfter = material.InventoryItem.Quantity,
                Reference = $"MT-{id}",
                Notes = "Pengembalian alokasi material Maintenance Plan.",
                CreatedById = ControllerHelper.GetUserId(User),
                CreatedAt = now
            });
            material.AllocatedQuantity = material.ReceivedQuantity;
        }
        var plan = await _db.MaintenancePlans.FindAsync(id);
        if (plan is null) return NotFound();
        _db.MaintenancePlans.Remove(plan);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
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

        var purchaseRequests = await _db.PurchaseRequests
            .Where(p => p.Status != "rejected"
                && p.Status != "cancelled"
                && (p.ApprovedAt.HasValue
                    ? DateOnly.FromDateTime(p.ApprovedAt.Value) >= start && DateOnly.FromDateTime(p.ApprovedAt.Value) <= end
                    : p.CreatedAt >= new DateTime(year, m, 1, 0, 0, 0, DateTimeKind.Utc)
                        && p.CreatedAt <= new DateTime(year, m, DateTime.DaysInMonth(year, m), 23, 59, 59, DateTimeKind.Utc)))
            .ToListAsync();
        if (warehouse.HasValue)
            purchaseRequests = purchaseRequests.Where(p => p.WarehouseId == warehouse.Value).ToList();
        foreach (var po in purchaseRequests)
        {
            var date = po.ApprovedAt ?? po.CreatedAt;
            var localDate = TimeHelper.ToLocal(date);
            events.Add((DateOnly.FromDateTime(localDate), new
            {
                date = DateOnly.FromDateTime(localDate),
                kind = "purchase_order",
                id = po.Id,
                title = $"{po.RequestNumber} · {po.SupplierName}",
                type = po.Status,
                asset = po.ItemName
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
        var role = User.FindFirst("role")?.Value;
        if (role != Roles.WarehouseStaff)
            return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Hanya Staff Warehouse yang dapat mengelola Maintenance Plan." });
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

    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] MaintenanceStatusRequest req)
    {
        var role = User.FindFirst("role")?.Value;
        if (role != Roles.WarehouseStaff)
            return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Hanya Staff Warehouse yang dapat mengubah status Maintenance Plan." });
        var plan = await _db.MaintenancePlans
            .Include(p => p.Asset)
            .Include(p => p.Warehouse)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (plan is null) return NotFound();

        var status = NormalizeExecutionStatus(req.Status);
        plan.ExecutionStatus = status;
        if (status is "completed" or "cancelled") plan.IsActive = false;
        if (status == "scheduled" || status == "in_progress") plan.IsActive = true;
        if (status == "cancelled")
            await ReverseAllocatedMaterialsAsync(plan.Id, ControllerHelper.GetUserId(User));

        await _db.SaveChangesAsync();
        var title = status == "cancelled"
            ? $"Maintenance dibatalkan: {plan.Title}"
            : status == "completed"
                ? $"Maintenance selesai: {plan.Title}"
                : $"Maintenance diperbarui: {plan.Title}";
        await AddMaintenanceNotificationAsync(
            plan,
            title,
            $"Mesin {plan.MachineName} ({plan.MachineNumber}) berstatus {plan.ExecutionStatus}.",
            $"maintenance_status_{plan.Id}_{status}");
        await _db.Entry(plan).Collection(p => p.Materials).Query().Include(m => m.InventoryItem).LoadAsync();
        return Ok(DtoMapper.ToDto(plan, null));
    }

    [HttpPost("{id:int}/complete")]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
    public async Task<IActionResult> Complete(int id, [FromBody] Dictionary<string, string?>? body)
    {
        var role = User.FindFirst("role")?.Value;
        if (role != Roles.WarehouseStaff)
            return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Hanya Staff Warehouse yang dapat menyelesaikan Maintenance Plan." });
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

        plan.LastDate = today;
        plan.ExecutionStatus = "completed";
        plan.IsActive = false;

        await _db.SaveChangesAsync();
        await AddMaintenanceNotificationAsync(
            plan,
            $"Maintenance selesai: {plan.Title}",
            $"Mesin {plan.MachineName} ({plan.MachineNumber}) telah selesai dipelihara.",
            $"maintenance_completed_{plan.Id}");
        return Ok(DtoMapper.ToDto(plan, null));
    }

    private static string NormalizeExecutionStatus(string? status) => status?.Trim().ToLowerInvariant() switch
    {
        "in progress" or "in_progress" => "in_progress",
        "completed" => "completed",
        "cancelled" or "canceled" => "cancelled",
        _ => "scheduled"
    };

    private async Task<(object? Error, List<(int ItemId, int Quantity)> Items)> ValidateMaterialsAsync(
        int warehouseId,
        List<MaintenancePlanMaterialRequest>? materials)
    {
        if (materials is null || materials.Count == 0)
            return (null, []);

        var ids = materials.Select(m => m.InventoryItem).Distinct().ToList();
        if (ids.Count != materials.Count)
            return (new { materials = "Satu material hanya boleh dipilih satu kali." }, []);

        var items = await _db.InventoryItems
            .Where(i => i.WarehouseId == warehouseId && ids.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id);
        if (items.Count != ids.Count)
            return (new { materials = "Semua material harus berasal dari inventory warehouse yang dipilih." }, []);

        var validated = new List<(int ItemId, int Quantity)>();
        foreach (var material in materials)
        {
            if (material.QuantityRequired <= 0)
                return (new { materials = "Jumlah material yang dibutuhkan harus lebih dari 0." }, []);
            if (!items.TryGetValue(material.InventoryItem, out _))
                return (new { materials = "Material tidak ditemukan pada inventory warehouse." }, []);
            validated.Add((material.InventoryItem, material.QuantityRequired));
        }
        return (null, validated);
    }

    private async Task AddMaterialsAsync(int planId, List<(int ItemId, int Quantity)> materials, int? userId)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        foreach (var material in materials)
        {
            var item = await _db.InventoryItems.FindAsync(material.ItemId);
            if (item is null)
                throw new InvalidOperationException("Material inventory tidak ditemukan.");
            var allocated = Math.Min(material.Quantity, item.Quantity);
            if (allocated > 0)
            {
                item.Quantity -= allocated;
                item.UpdatedAt = DateTime.UtcNow;
            }
            var status = allocated == material.Quantity
                ? "released_for_maintenance"
                : allocated > 0
                    ? "partially_allocated"
                    : "pending_allocation";
            _db.MaintenancePlanMaterials.Add(new MaintenancePlanMaterial
            {
                PlanId = planId,
                InventoryItemId = material.ItemId,
                QuantityRequired = material.Quantity,
                AllocatedQuantity = allocated,
                ReceivedQuantity = 0,
                MaterialStatus = status,
                IsAllocated = allocated > 0
            });
            if (allocated > 0)
            {
                await _db.SaveChangesAsync();
                var balance = item.Quantity;
                _db.StockMovements.Add(new StockMovement
                {
                    ItemId = item.Id,
                    MovementType = "out",
                    Quantity = allocated,
                    Change = -allocated,
                    BalanceAfter = balance,
                    Reference = $"MT-{planId}",
                    Notes = "Alokasi material untuk Maintenance Plan.",
                    CreatedById = userId,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task ReverseAllocatedMaterialsAsync(int planId, int? userId)
    {
        var materials = await _db.MaintenancePlanMaterials
            .Include(m => m.InventoryItem)
            .Where(m => m.PlanId == planId)
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var material in materials)
        {
            var reversal = material.AllocatedQuantity - material.ReceivedQuantity;
            if (reversal <= 0) continue;
            material.InventoryItem.Quantity += reversal;
            material.InventoryItem.UpdatedAt = now;
            material.AllocatedQuantity = material.ReceivedQuantity;
            material.MaterialStatus = "cancelled";
            _db.StockMovements.Add(new StockMovement
            {
                ItemId = material.InventoryItemId,
                MovementType = "in",
                Quantity = reversal,
                Change = reversal,
                BalanceAfter = material.InventoryItem.Quantity,
                Reference = $"MT-{planId}",
                Notes = "Pengembalian alokasi material Maintenance Plan.",
                CreatedById = userId,
                CreatedAt = now
            });
        }
        await _db.SaveChangesAsync();
    }

    private async Task AddMaintenanceNotificationAsync(
        MaintenancePlan plan,
        string title,
        string message,
        string dedupKey)
    {
        var key = $"{dedupKey}:{plan.Id}";
        if (await _db.Notifications.AnyAsync(n => n.DedupKey == key && !n.IsDeleted))
            return;

        var userIds = await _db.Users
            .Where(u => u.IsActive
                && (u.Role == Roles.SuperAdmin
                    || (u.Role == Roles.WarehouseAdmin && u.WarehouseId == plan.WarehouseId)
                    || (u.Role == Roles.WarehouseStaff && u.WarehouseId == plan.WarehouseId)))
            .Select(u => u.Id)
            .ToListAsync();
        foreach (var userId in userIds)
        {
            _db.Notifications.Add(new Notification
            {
                UserId = userId,
                WarehouseId = plan.WarehouseId,
                Title = title,
                Message = $"{message} Jadwal: {plan.NextDate:dd MMM yyyy}.",
                Level = plan.Priority == "high" || plan.ExecutionStatus == "cancelled" ? "danger" : "info",
                RelatedEntityType = "maintenance_plan",
                RelatedEntityId = plan.Id,
                TargetUrl = "/maintenance",
                DedupKey = key,
                CreatedAt = DateTime.UtcNow
            });
        }
        await _db.SaveChangesAsync();
    }
}

[ApiController]
[Route("api/maintenance/histories")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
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
