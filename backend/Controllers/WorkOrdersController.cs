using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;
using MusashiWms.Api.Services;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/work-orders")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.MaintenanceSupervisor)]
public class WorkOrdersController : ControllerBase
{
    private readonly WmsDbContext _db;
    private readonly WmsBusinessService _biz;
    private readonly IWebHostEnvironment _env;

    public WorkOrdersController(WmsDbContext db, WmsBusinessService biz, IWebHostEnvironment env)
    {
        _db = db;
        _biz = biz;
        _env = env;
    }

    private IQueryable<WorkOrder> BaseQuery() => _db.WorkOrders
        .Include(w => w.Asset)
        .Include(w => w.Warehouse)
        .Include(w => w.Zone)
        .Include(w => w.AssignedTo)
        .Include(w => w.CreatedBy)
        .Include(w => w.Attachments).ThenInclude(a => a.UploadedBy);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] int? warehouse,
        [FromQuery] int? zone,
        [FromQuery] int? asset,
        [FromQuery(Name = "assigned_to")] int? assignedTo,
        [FromQuery(Name = "wo_type")] string? woType,
        [FromQuery(Name = "due_from")] DateOnly? dueFrom,
        [FromQuery(Name = "due_to")] DateOnly? dueTo,
        [FromQuery(Name = "due_today")] bool? dueToday,
        [FromQuery] bool? active,
        [FromQuery] string? search,
        [FromQuery] string? ordering)
    {
        await _biz.RefreshOverdueAsync();
        var q = BaseQuery();

        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(w => w.Status == status);
        if (!string.IsNullOrWhiteSpace(priority)) q = q.Where(w => w.Priority == priority);
        if (warehouse.HasValue) q = q.Where(w => w.WarehouseId == warehouse.Value);
        if (zone.HasValue) q = q.Where(w => w.ZoneId == zone.Value);
        if (asset.HasValue) q = q.Where(w => w.AssetId == asset.Value);
        if (assignedTo.HasValue) q = q.Where(w => w.AssignedToId == assignedTo.Value);
        if (!string.IsNullOrWhiteSpace(woType)) q = q.Where(w => w.WoType == woType);
        if (dueFrom.HasValue) q = q.Where(w => w.DueDate >= dueFrom.Value);
        if (dueTo.HasValue) q = q.Where(w => w.DueDate <= dueTo.Value);
        if (dueToday == true)
        {
            var today = TimeHelper.LocalDate();
            q = q.Where(w => w.DueDate == today && WorkOrder.ActiveStatuses.Contains(w.Status));
        }
        if (active == true)
            q = q.Where(w => WorkOrder.ActiveStatuses.Contains(w.Status));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(w => w.WoNumber.ToLower().Contains(s)
                || w.Title.ToLower().Contains(s)
                || w.Description.ToLower().Contains(s)
                || (w.Asset != null && (w.Asset.Name.ToLower().Contains(s) || w.Asset.AssetId.ToLower().Contains(s))));
        }

        q = ordering switch
        {
            "-due_date" => q.OrderByDescending(w => w.DueDate).ThenByDescending(w => w.Id),
            "created_at" => q.OrderBy(w => w.CreatedAt),
            "-created_at" => q.OrderByDescending(w => w.CreatedAt),
            "priority" => q.OrderBy(w => w.Priority),
            "-priority" => q.OrderByDescending(w => w.Priority),
            "status" => q.OrderBy(w => w.Status),
            "-status" => q.OrderByDescending(w => w.Status),
            "wo_number" => q.OrderBy(w => w.WoNumber),
            "-wo_number" => q.OrderByDescending(w => w.WoNumber),
            _ => q.OrderBy(w => w.DueDate).ThenByDescending(w => w.Id)
        };

        var projected = q.Select(w => DtoMapper.ToDto(w, Request));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        await _biz.RefreshOverdueAsync();
        var wo = await BaseQuery().FirstOrDefaultAsync(w => w.Id == id);
        return wo is null ? NotFound() : Ok(DtoMapper.ToDto(wo, Request));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] WorkOrderWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Title) || !req.Warehouse.HasValue || !req.DueDate.HasValue)
            return BadRequest(new { detail = "Title, warehouse, dan due_date wajib diisi." });

        if (req.Zone.HasValue)
        {
            var z = await _db.WarehouseZones.FindAsync(req.Zone.Value);
            if (z is null || z.WarehouseId != req.Warehouse.Value)
                return BadRequest(new { zone = "Zona bukan bagian dari warehouse yang dipilih." });
        }
        if (req.Asset.HasValue)
        {
            var a = await _db.Assets.FindAsync(req.Asset.Value);
            if (a is null || a.WarehouseId != req.Warehouse.Value)
                return BadRequest(new { asset = "Aset bukan milik warehouse yang dipilih." });
        }

        var allNums = await _db.WorkOrders.Select(w => w.WoNumber).ToListAsync();
        var maxNum = allNums
            .Select(n => n.Length > 3 && int.TryParse(n[3..], out var v) ? v : 0)
            .DefaultIfEmpty(1000)
            .Max();

        var userId = ControllerHelper.GetUserId(User);
        var wo = new WorkOrder
        {
            WoNumber = $"WO-{maxNum + 1}",
            Title = req.Title.Trim(),
            Description = req.Description ?? string.Empty,
            AssetId = req.Asset,
            WarehouseId = req.Warehouse.Value,
            ZoneId = req.Zone,
            WoType = string.IsNullOrWhiteSpace(req.WoType) ? "corrective" : req.WoType,
            Priority = string.IsNullOrWhiteSpace(req.Priority) ? "medium" : req.Priority,
            Status = string.IsNullOrWhiteSpace(req.Status) ? "open" : req.Status,
            DueDate = req.DueDate.Value,
            AssignedToId = req.AssignedTo,
            CreatedById = userId,
            Notes = req.Notes ?? string.Empty,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.WorkOrders.Add(wo);
        await _db.SaveChangesAsync();

        if (wo.Status == "completed")
            await AfterStatusChangeAsync(wo);

        await _biz.LogWorkOrderEventAsync(wo.Id, userId, "created", $"Work order dibuat dengan status {WorkOrder.GetStatusDisplay(wo.Status)}");

        var created = await BaseQuery().FirstAsync(w => w.Id == wo.Id);
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(created, Request));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.MaintenanceSupervisor, Roles.Technician)]
    public async Task<IActionResult> Update(int id, [FromBody] WorkOrderWriteRequest req)
    {
        var wo = await BaseQuery().FirstOrDefaultAsync(w => w.Id == id);
        if (wo is null) return NotFound();

        var userId = ControllerHelper.GetUserId(User);
        var isTech = ControllerHelper.GetUserRole(User) == Roles.Technician && !ControllerHelper.IsSuperuser(User);
        if (isTech)
        {
            if (wo.AssignedToId != userId)
                return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Anda hanya dapat mengubah work order yang ditugaskan kepada Anda." });
        }

        var oldStatus = wo.Status;
        if (isTech)
        {
            if (req.Status is not null) wo.Status = req.Status;
            if (req.Notes is not null) wo.Notes = req.Notes;
        }
        else
        {
            var whId = req.Warehouse ?? wo.WarehouseId;
            var zoneId = req.Zone.HasValue || HttpMethods.IsPut(Request.Method) ? req.Zone : wo.ZoneId;
            var assetId = req.Asset.HasValue || HttpMethods.IsPut(Request.Method) ? req.Asset : wo.AssetId;

            if (zoneId.HasValue)
            {
                var z = await _db.WarehouseZones.FindAsync(zoneId.Value);
                if (z is null || z.WarehouseId != whId)
                    return BadRequest(new { zone = "Zona bukan bagian dari warehouse yang dipilih." });
            }
            if (assetId.HasValue)
            {
                var a = await _db.Assets.FindAsync(assetId.Value);
                if (a is null || a.WarehouseId != whId)
                    return BadRequest(new { asset = "Aset bukan milik warehouse yang dipilih." });
            }

            if (req.Title is not null) wo.Title = req.Title.Trim();
            if (req.Description is not null) wo.Description = req.Description;
            wo.AssetId = assetId;
            wo.WarehouseId = whId;
            wo.ZoneId = zoneId;
            if (req.WoType is not null) wo.WoType = req.WoType;
            if (req.Priority is not null) wo.Priority = req.Priority;
            if (req.Status is not null) wo.Status = req.Status;
            if (req.DueDate.HasValue) wo.DueDate = req.DueDate.Value;
            if (req.AssignedTo.HasValue || HttpMethods.IsPut(Request.Method)) wo.AssignedToId = req.AssignedTo;
            if (req.Notes is not null) wo.Notes = req.Notes;
        }

        wo.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        if (wo.Status != oldStatus)
        {
            await AfterStatusChangeAsync(wo);
            await _biz.LogWorkOrderEventAsync(wo.Id, userId, "status", $"Status diubah dari {oldStatus} ke {wo.Status}");
        }
        else
        {
            await _biz.LogWorkOrderEventAsync(wo.Id, userId, "updated", "Data work order diperbarui");
        }

        var updated = await BaseQuery().FirstAsync(w => w.Id == wo.Id);
        return Ok(DtoMapper.ToDto(updated, Request));
    }

    private async Task AfterStatusChangeAsync(WorkOrder wo)
    {
        if (wo.Status == "completed")
        {
            wo.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            if (wo.AssetId.HasValue && !await _db.MaintenanceHistories.AnyAsync(h => h.WorkOrderId == wo.Id))
            {
                _db.MaintenanceHistories.Add(new MaintenanceHistory
                {
                    AssetId = wo.AssetId.Value,
                    WorkOrderId = wo.Id,
                    MaintenanceType = wo.WoType,
                    PerformedById = wo.AssignedToId,
                    PerformedAt = TimeHelper.LocalDate(),
                    Notes = string.IsNullOrWhiteSpace(wo.Notes) ? wo.Title : wo.Notes,
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
            }
        }
        else if (wo.CompletedAt.HasValue)
        {
            wo.CompletedAt = null;
            await _db.SaveChangesAsync();
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var wo = await _db.WorkOrders.Include(w => w.Attachments).FirstOrDefaultAsync(w => w.Id == id);
        if (wo is null) return NotFound();
        foreach (var att in wo.Attachments)
            ControllerHelper.DeleteMediaFile(att.File, _env);
        _db.WorkOrders.Remove(wo);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id:int}/attachments")]
    public async Task<IActionResult> ListAttachments(int id)
    {
        var wo = await _db.WorkOrders.Include(w => w.Attachments).ThenInclude(a => a.UploadedBy).FirstOrDefaultAsync(w => w.Id == id);
        if (wo is null) return NotFound();
        return Ok(wo.Attachments.OrderByDescending(a => a.CreatedAt).Select(a => DtoMapper.ToDto(a, Request)));
    }

    [HttpPost("{id:int}/attachments")]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.MaintenanceSupervisor, Roles.Technician)]
    public async Task<IActionResult> UploadAttachment(int id)
    {
        var wo = await _db.WorkOrders.FindAsync(id);
        if (wo is null) return NotFound();

        var form = await Request.ReadFormAsync();
        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
            return BadRequest(new { file = "File wajib dipilih." });

        var relPath = await ControllerHelper.SaveMediaFileAsync(file, "work_orders", _env);
        var userId = ControllerHelper.GetUserId(User);
        var att = new WorkOrderAttachment
        {
            WorkOrderId = wo.Id,
            File = relPath,
            Description = form["description"].ToString(),
            UploadedById = userId,
            CreatedAt = DateTime.UtcNow
        };
        _db.WorkOrderAttachments.Add(att);
        await _db.SaveChangesAsync();
        await _biz.LogWorkOrderEventAsync(wo.Id, userId, "attachment", $"Mengunggah dokumentasi: {file.FileName}");
        await _db.Entry(att).Reference(a => a.UploadedBy).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(att, Request));
    }

    [HttpDelete("{id:int}/attachments/{attId:int}")]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.MaintenanceSupervisor, Roles.Technician)]
    public async Task<IActionResult> DeleteAttachment(int id, int attId)
    {
        var att = await _db.WorkOrderAttachments.FirstOrDefaultAsync(a => a.WorkOrderId == id && a.Id == attId);
        if (att is null) return BadRequest(new { detail = "Lampiran tidak ditemukan." });
        ControllerHelper.DeleteMediaFile(att.File, _env);
        _db.WorkOrderAttachments.Remove(att);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> History(int id)
    {
        if (!await _db.WorkOrders.AnyAsync(w => w.Id == id)) return NotFound();
        var logs = await _db.WorkOrderLogs
            .Include(l => l.User)
            .Where(l => l.WorkOrderId == id)
            .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
            .Select(l => new WorkOrderLogDto
            {
                Id = l.Id,
                Action = l.Action,
                Detail = l.Detail,
                UserName = l.User != null ? l.User.DisplayName : null,
                CreatedAt = l.CreatedAt
            })
            .ToListAsync();
        return Ok(logs);
    }
}
