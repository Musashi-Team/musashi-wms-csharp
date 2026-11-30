using System.Net.Mail;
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
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class WorkOrdersController : ControllerBase
{
    private readonly WmsDbContext _db;
    private readonly WmsBusinessService _biz;
    private readonly IWebHostEnvironment _env;
    private readonly SupplierEmailService _supplierEmail;
    private readonly ILogger<WorkOrdersController> _logger;

    public WorkOrdersController(
        WmsDbContext db,
        WmsBusinessService biz,
        IWebHostEnvironment env,
        SupplierEmailService supplierEmail,
        ILogger<WorkOrdersController> logger)
    {
        _db = db;
        _biz = biz;
        _env = env;
        _supplierEmail = supplierEmail;
        _logger = logger;
    }

    private IQueryable<WorkOrder> BaseQuery() => _db.WorkOrders
        .Include(w => w.Asset)
        .Include(w => w.InventoryItem)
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
                || w.ProductName.ToLower().Contains(s)
                || w.ProductSku.ToLower().Contains(s)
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

    [HttpGet("supplier-email-status")]
    public IActionResult SupplierEmailStatus() => Ok(new { configured = _supplierEmail.IsConfigured });

    [HttpPost]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
    public async Task<IActionResult> Create([FromBody] WorkOrderWriteRequest req)
    {
        if (!req.Warehouse.HasValue || !req.InventoryItem.HasValue || !req.OrderDate.HasValue)
            return BadRequest(new { detail = "Produk, warehouse, dan tanggal pemesanan wajib diisi." });
        if (string.IsNullOrWhiteSpace(req.SupplierEmail) || !MailAddress.TryCreate(req.SupplierEmail.Trim(), out _))
            return BadRequest(new { supplier_email = "Email supplier wajib diisi dengan alamat yang valid." });
        if (!req.Quantity.HasValue || req.Quantity.Value < 1)
            return BadRequest(new { quantity = "Jumlah pesanan minimal 1." });
        var processingDays = req.SupplierProcessingDays ?? 3;
        var shippingDays = req.ShippingDays ?? 3;
        var inboundDays = req.InboundDays ?? 2;
        if (!TryGetArrivalDate(req.OrderDate.Value, processingDays, shippingDays, inboundDays, out var arrivalDate))
            return BadRequest(new { lead_time = "Durasi tiap tahap harus minimal 0 hari dan estimasi tanggal tiba harus valid." });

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
        var item = await _db.InventoryItems.FindAsync(req.InventoryItem.Value);
        if (item is null || item.WarehouseId != req.Warehouse.Value)
            return BadRequest(new { inventory_item = "Produk bukan milik warehouse yang dipilih." });

        var allNums = await _db.WorkOrders.Select(w => w.WoNumber).ToListAsync();
        var maxNum = allNums
            .Select(n => n.Length > 3 && int.TryParse(n[3..], out var v) ? v : 0)
            .DefaultIfEmpty(1000)
            .Max();

        var userId = ControllerHelper.GetUserId(User);
        var wo = new WorkOrder
        {
            WoNumber = $"WO-{maxNum + 1}",
            Title = item.Name,
            Description = req.Description ?? string.Empty,
            AssetId = req.Asset,
            InventoryItemId = item.Id,
            ProductSku = item.Sku,
            ProductName = item.Name,
            SupplierEmail = req.SupplierEmail.Trim(),
            QuantityRequested = req.Quantity.Value,
            OrderDate = req.OrderDate.Value,
            IsUrgent = req.IsUrgent ?? false,
            SupplierProcessingDays = processingDays,
            ShippingDays = shippingDays,
            InboundDays = inboundDays,
            WarehouseId = req.Warehouse.Value,
            ZoneId = req.Zone,
            WoType = string.IsNullOrWhiteSpace(req.WoType) ? "corrective" : req.WoType,
            Priority = string.IsNullOrWhiteSpace(req.Priority) ? "medium" : req.Priority,
            Status = "pending_approval",
            DueDate = arrivalDate,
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

    [HttpPost("{id:int}/approve")]
    [RolePermission(Roles.SuperAdmin)]
    public async Task<IActionResult> Approve(int id)
    {
        var wo = await BaseQuery().FirstOrDefaultAsync(w => w.Id == id);
        if (wo is null) return NotFound();
        if (wo.Status != "pending_approval")
            return Conflict(new { status = "Hanya Request PO yang menunggu persetujuan yang dapat di-approve." });
        if (!_supplierEmail.IsConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                detail = "Konfigurasi SMTP supplier belum lengkap. Request tetap menunggu persetujuan."
            });

        try
        {
            await _supplierEmail.SendPurchaseOrderAsync(wo);
        }
        catch (SmtpException ex)
        {
            _logger.LogError(ex, "Gagal mengirim PO {WorkOrderNumber} ke supplier.", wo.WoNumber);
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                detail = "Email ke supplier gagal dikirim. Request tetap menunggu persetujuan."
            });
        }
        catch (FormatException ex)
        {
            _logger.LogError(ex, "Alamat email supplier atau pengirim tidak valid untuk PO {WorkOrderNumber}.", wo.WoNumber);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                detail = "Alamat email SMTP tidak valid. Request tetap menunggu persetujuan."
            });
        }

        var userId = ControllerHelper.GetUserId(User);
        wo.Status = "approved";
        wo.SupplierEmailSentAt = DateTime.UtcNow;
        wo.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _biz.LogWorkOrderEventAsync(wo.Id, userId, "approved", "Request PO disetujui dan email pesanan berhasil dikirim ke supplier.");
        var approved = await BaseQuery().FirstAsync(w => w.Id == wo.Id);
        return Ok(DtoMapper.ToDto(approved, Request));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin)]
    public async Task<IActionResult> Update(int id, [FromBody] WorkOrderWriteRequest req)
    {
        var wo = await BaseQuery().FirstOrDefaultAsync(w => w.Id == id);
        if (wo is null) return NotFound();

        var userId = ControllerHelper.GetUserId(User);
        var isSuperAdmin = ControllerHelper.IsSuperuser(User) || ControllerHelper.GetUserRole(User) == Roles.SuperAdmin;
        if (req.Status == "approved" && !isSuperAdmin)
            return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Hanya Super Admin yang dapat menyetujui Request PO." });
        if (req.Status == "approved")
            return Conflict(new { detail = "Gunakan endpoint approve agar email supplier terkirim sebelum status berubah." });
        var oldStatus = wo.Status;
        if (wo.Status == "pending_approval" && req.Status is not null && req.Status != "pending_approval")
            return Conflict(new { status = "Status Request PO hanya dapat berubah melalui proses approval." });
        var whId = req.Warehouse ?? wo.WarehouseId;
        var zoneId = req.Zone.HasValue || HttpMethods.IsPut(Request.Method) ? req.Zone : wo.ZoneId;
        var assetId = req.Asset.HasValue || HttpMethods.IsPut(Request.Method) ? req.Asset : wo.AssetId;
        var inventoryItemId = req.InventoryItem.HasValue || HttpMethods.IsPut(Request.Method) ? req.InventoryItem : wo.InventoryItemId;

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
        if (inventoryItemId.HasValue)
        {
            var item = await _db.InventoryItems.FindAsync(inventoryItemId.Value);
            if (item is null || item.WarehouseId != whId)
                return BadRequest(new { inventory_item = "Produk bukan milik warehouse yang dipilih." });
            wo.ProductSku = item.Sku;
            wo.ProductName = item.Name;
            if (req.InventoryItem.HasValue) wo.Title = item.Name;
        }

        if (req.Title is not null) wo.Title = req.Title.Trim();
        if (req.Description is not null) wo.Description = req.Description;
        if (req.SupplierEmail is not null)
        {
            if (!MailAddress.TryCreate(req.SupplierEmail.Trim(), out _))
                return BadRequest(new { supplier_email = "Email supplier tidak valid." });
            wo.SupplierEmail = req.SupplierEmail.Trim();
        }
        if (req.Quantity.HasValue)
        {
            if (req.Quantity.Value < 1)
                return BadRequest(new { quantity = "Jumlah pesanan minimal 1." });
            wo.QuantityRequested = req.Quantity.Value;
        }
        var orderDate = req.OrderDate ?? wo.OrderDate;
        var processingDays = req.SupplierProcessingDays ?? wo.SupplierProcessingDays;
        var shippingDays = req.ShippingDays ?? wo.ShippingDays;
        var inboundDays = req.InboundDays ?? wo.InboundDays;
        if (!TryGetArrivalDate(orderDate, processingDays, shippingDays, inboundDays, out var arrivalDate))
            return BadRequest(new { lead_time = "Durasi tiap tahap harus minimal 0 hari dan estimasi tanggal tiba harus valid." });
        wo.OrderDate = orderDate;
        wo.SupplierProcessingDays = processingDays;
        wo.ShippingDays = shippingDays;
        wo.InboundDays = inboundDays;
        if (req.IsUrgent.HasValue) wo.IsUrgent = req.IsUrgent.Value;
        wo.AssetId = assetId;
        wo.InventoryItemId = inventoryItemId;
        if (req.OrderDate.HasValue || req.SupplierProcessingDays.HasValue || req.ShippingDays.HasValue || req.InboundDays.HasValue)
            wo.DueDate = arrivalDate;
        wo.WarehouseId = whId;
        wo.ZoneId = zoneId;
        if (req.WoType is not null) wo.WoType = req.WoType;
        if (req.Priority is not null) wo.Priority = req.Priority;
        if (req.Status is not null) wo.Status = req.Status;
        if (req.DueDate.HasValue) wo.DueDate = req.DueDate.Value;
        if (req.AssignedTo.HasValue || HttpMethods.IsPut(Request.Method)) wo.AssignedToId = req.AssignedTo;
        if (req.Notes is not null) wo.Notes = req.Notes;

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

    private static bool TryGetArrivalDate(
        DateOnly orderDate,
        int processingDays,
        int shippingDays,
        int inboundDays,
        out DateOnly arrivalDate)
    {
        var leadTimeDays = 1L + processingDays + (long)shippingDays + inboundDays;
        var availableDays = DateOnly.MaxValue.DayNumber - orderDate.DayNumber;
        if (processingDays < 0 || shippingDays < 0 || inboundDays < 0 || leadTimeDays > availableDays)
        {
            arrivalDate = default;
            return false;
        }

        arrivalDate = orderDate.AddDays((int)leadTimeDays);
        return true;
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
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin)]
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
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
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
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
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
