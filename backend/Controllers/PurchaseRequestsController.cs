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
[Route("api/purchase-requests")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class PurchaseRequestsController(
    WmsDbContext db,
    SupplierEmailService supplierEmail,
    PurchaseOrderDocumentService purchaseOrderDocument) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        var query = db.PurchaseRequests.AsQueryable();
        if (user.Role == Roles.WarehouseAdmin)
        {
            if (!user.WarehouseId.HasValue) return Forbid();
            query = query.Where(r => r.WarehouseId == user.WarehouseId.Value);
        }
        else if (user.Role != Roles.SuperAdmin)
            return Forbid();

        var requests = await QueryWithDetails(query).OrderByDescending(r => r.CreatedAt).ToListAsync();
        return Ok(requests.Select(ToDto));
    }

    [HttpGet("reorder/items")]
    public async Task<IActionResult> ReorderItems()
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.WarehouseAdmin || !user.WarehouseId.HasValue) return Forbid();

        var activeKeys = await db.PurchaseRequestLines
            .Where(line => line.ActiveReorderItemKey != null)
            .Select(line => line.ActiveReorderItemKey!.Value)
            .ToListAsync();
        var activeItemIds = activeKeys.ToHashSet();
        var inventoryItems = await db.InventoryItems.AsNoTracking()
            .Where(item => item.WarehouseId == user.WarehouseId.Value && item.StockRuleEnabled)
            .OrderBy(item => item.Name)
            .ToListAsync();

        var candidates = inventoryItems
            .Where(item => IsReorderEligible(item) && !activeItemIds.Contains(item.Id))
            .Select(item => new ReorderCandidateDto
            {
                Id = item.Id,
                Name = item.Name,
                Sku = item.Sku,
                Category = item.Category,
                CurrentStock = item.Quantity,
                MinStock = item.MinStock,
                NormalStock = item.NormalStock,
                MaxStock = item.MaxStock,
                ReorderLevel = item.ReorderLevel,
                ReorderQuantity = item.ReorderQuantity,
                RecommendedQuantity = RecommendedReorderQuantity(item),
                Unit = item.Unit
            })
            .Where(item => item.RecommendedQuantity > 0)
            .ToList();
        return Ok(candidates);
    }

    [HttpPost("reorder")]
    public async Task<IActionResult> CreateReorder([FromBody] PurchaseRequestReorderCreateRequest body)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.WarehouseAdmin || !user.WarehouseId.HasValue) return Forbid();
        if (string.IsNullOrWhiteSpace(body.SupplierName) || body.SupplierName.Trim().Length > 160)
            return BadRequest(new { supplier_name = "Nama supplier wajib diisi (maksimal 160 karakter)." });
        if (!MailAddress.TryCreate(body.SupplierEmail, out var mailAddress)
            || !string.Equals(mailAddress.Address, body.SupplierEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { supplier_email = "Alamat email supplier tidak valid." });
        if (string.IsNullOrWhiteSpace(body.Reason))
            return BadRequest(new { reason = "Alasan pembelian wajib diisi." });
        if (body.Items.Count is < 1 or > 100)
            return BadRequest(new { items = "Pilih antara 1 dan 100 barang reorder." });
        if (body.Items.Select(item => item.Item).Distinct().Count() != body.Items.Count)
            return BadRequest(new { items = "Daftar barang tidak boleh berisi duplikat." });
        if (body.Items.Any(item => item.Item <= 0 || item.RequestedQuantity <= 0 || item.EstimatedUnitPrice < 0))
            return BadRequest(new { items = "Barang, jumlah pesanan, dan estimasi harga harus valid dan tidak negatif." });
        var requestedTotal = body.Items.Sum(item => (long)item.RequestedQuantity);
        if (requestedTotal > int.MaxValue)
            return BadRequest(new { items = "Total jumlah pesanan melampaui batas sistem." });

        await using var tx = await db.Database.BeginTransactionAsync();
        var itemIds = body.Items.Select(item => item.Item).ToArray();
        var inventoryItems = await db.InventoryItems
            .Where(item => itemIds.Contains(item.Id) && item.WarehouseId == user.WarehouseId.Value)
            .OrderBy(item => item.Id)
            .ToListAsync();
        if (inventoryItems.Count != itemIds.Length)
            return BadRequest(new { items = "Satu atau lebih barang tidak ditemukan pada warehouse Anda." });

        var duplicate = await db.PurchaseRequestLines.AnyAsync(line =>
            itemIds.Contains(line.ActiveReorderItemKey ?? 0));
        if (duplicate)
            return Conflict(new { items = "Satu atau lebih barang sudah memiliki Purchase Request reorder yang belum selesai." });

        var requestsByItem = body.Items.ToDictionary(item => item.Item);
        foreach (var item in inventoryItems)
        {
            var input = requestsByItem[item.Id];
            if (!item.StockRuleEnabled || !IsReorderEligible(item))
                return Conflict(new { items = $"{item.Name} tidak lagi memenuhi kriteria reorder." });
            if (item.MaxStock > 0 && (long)item.Quantity + input.RequestedQuantity > item.MaxStock)
                return BadRequest(new { items = $"Jumlah untuk {item.Name} melebihi stok maksimum yang diizinkan." });
        }

        var now = DateTime.UtcNow;
        var firstItem = inventoryItems[0];
        var purchaseRequest = new PurchaseRequest
        {
            RequestNumber = $"PR-{now:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            RequestType = "stock_reorder",
            RequestedById = user.Id,
            WarehouseId = user.WarehouseId.Value,
            ItemId = firstItem.Id,
            ItemName = firstItem.Name,
            ItemSku = firstItem.Sku,
            Unit = firstItem.Unit,
            AvailableQuantity = firstItem.Quantity,
            RequestedQuantity = (int)requestedTotal,
            ShortageQuantity = (int)requestedTotal,
            SupplierName = body.SupplierName.Trim(),
            SupplierEmail = mailAddress.Address,
            EstimatedPrice = requestsByItem[firstItem.Id].EstimatedUnitPrice,
            Reason = body.Reason.Trim(),
            Notes = body.Notes?.Trim() ?? string.Empty,
            Status = WorkflowStatuses.PendingApproval,
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var item in inventoryItems)
        {
            var input = requestsByItem[item.Id];
            purchaseRequest.Lines.Add(new PurchaseRequestLine
            {
                ItemId = item.Id,
                ItemName = item.Name,
                ItemSku = item.Sku,
                Category = item.Category,
                Unit = item.Unit,
                CurrentStock = item.Quantity,
                MinStock = item.MinStock,
                NormalStock = item.NormalStock,
                MaxStock = item.MaxStock,
                ReorderLevel = item.ReorderLevel,
                ReorderQuantity = item.ReorderQuantity,
                RequestedQuantity = input.RequestedQuantity,
                SupplierName = body.SupplierName.Trim(),
                SupplierEmail = mailAddress.Address,
                EstimatedUnitPrice = input.EstimatedUnitPrice,
                ActiveReorderItemKey = item.Id
            });
        }
        purchaseRequest.Logs.Add(new PurchaseRequestLog
        {
            UserId = user.Id,
            Action = "created",
            ToStatus = purchaseRequest.Status,
            Detail = $"Purchase Request reorder dibuat untuk {purchaseRequest.Lines.Count} jenis barang.",
            CreatedAt = now
        });
        db.PurchaseRequests.Add(purchaseRequest);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            var hasActiveDuplicate = await db.PurchaseRequestLines
                .AnyAsync(line => itemIds.Contains(line.ActiveReorderItemKey ?? 0));
            if (hasActiveDuplicate)
                return Conflict(new { items = "Satu atau lebih barang sudah memiliki Purchase Request reorder yang belum selesai." });
            throw;
        }

        await NotifySuperAdminsAsync(user.WarehouseId.Value,
            "Purchase Request reorder menunggu approval",
            $"{purchaseRequest.RequestNumber}: {purchaseRequest.Lines.Count} jenis barang.", "warning",
            "purchase_request", purchaseRequest.Id, $"/approval?purchaseRequestId={purchaseRequest.Id}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return StatusCode(StatusCodes.Status201Created, await LoadDtoAsync(purchaseRequest.Id));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.SuperAdmin && user.Role != Roles.WarehouseAdmin) return Forbid();
        var query = db.PurchaseRequests.Where(r => r.Id == id);
        if (user.Role == Roles.WarehouseAdmin)
        {
            if (!user.WarehouseId.HasValue) return Forbid();
            query = query.Where(r => r.WarehouseId == user.WarehouseId.Value);
        }
        var purchaseRequest = await QueryWithDetails(query).FirstOrDefaultAsync();
        return purchaseRequest is null ? NotFound() : Ok(ToDto(purchaseRequest));
    }

    [HttpPost("{id:int}/approve")]
    public async Task<IActionResult> Approve(int id, [FromBody] PurchaseDecisionRequest body)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.SuperAdmin) return Forbid();

        await using var tx = await db.Database.BeginTransactionAsync();
        var request = await db.PurchaseRequests
            .Include(p => p.StockRequest).ThenInclude(s => s!.Items)
            .Include(p => p.StockRequest).ThenInclude(s => s!.Requester)
            .Include(p => p.StockRequestItem)
            .Include(p => p.RequestedBy)
            .Include(p => p.Warehouse)
            .Include(p => p.Item)
            .Include(p => p.Lines).ThenInclude(line => line.Item)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (request is null) return NotFound();
        var claim = await db.PurchaseRequests
            .Where(p => p.Id == id && p.Status == WorkflowStatuses.PendingApproval)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Status, WorkflowStatuses.Approving));
        if (claim == 0)
            return Conflict(new { detail = "Purchase Request sudah diproses atau statusnya telah berubah." });

        var now = DateTime.UtcNow;
        request.Status = WorkflowStatuses.Approved;
        request.ApprovalStatus = WorkflowStatuses.Approved;
        request.ApproverId = user.Id;
        request.ApprovedByName = user.DisplayName;
        request.DecisionReason = body.Reason?.Trim() ?? string.Empty;
        request.ApprovedAt = now;
        request.VerificationToken = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        request.UpdatedAt = now;
        request.EmailStatus = "pending";
        request.EmailError = string.Empty;
        request.Approvals.Add(new PurchaseApproval
        {
            ApproverId = user.Id,
            Decision = "approved",
            Reason = request.DecisionReason,
            CreatedAt = now
        });
        request.Logs.Add(new PurchaseRequestLog
        {
            UserId = user.Id,
            Action = "approved",
            FromStatus = WorkflowStatuses.PendingApproval,
            ToStatus = WorkflowStatuses.Approved,
            Detail = request.DecisionReason,
            CreatedAt = now
        });
        if (request.RequestType == "spb_based")
        {
            if (request.StockRequest is null)
                return Conflict(new { detail = "SPB untuk Purchase Request tidak ditemukan." });
            var line = request.StockRequestItem
                ?? request.StockRequest.Items.FirstOrDefault(i => i.ItemId == request.ItemId);
            if (line is null) return Conflict(new { detail = "Rincian barang SPB tidak ditemukan." });
            request.StockRequest.Logs.Add(new StockRequestLog
            {
                UserId = user.Id,
                StockRequestItem = line,
                Action = "purchase_approved",
                FromStatus = line.Status,
                ToStatus = line.Status,
                Detail = $"Purchase Request {request.RequestNumber} disetujui.",
                CreatedAt = now
            });
            StockRequestsController.RefreshSummary(request.StockRequest);
            request.StockRequest.UpdatedAt = now;
        }
        else if (request.Lines.Count == 0)
            return Conflict(new { detail = "Detail barang Purchase Request tidak ditemukan." });
        if (request.MaintenancePlanMaterialId.HasValue)
        {
            var maintenanceMaterial = await db.MaintenancePlanMaterials
                .FirstOrDefaultAsync(m => m.Id == request.MaintenancePlanMaterialId.Value);
            if (maintenanceMaterial is not null)
                maintenanceMaterial.MaterialStatus = "pr_approved";
        }
        var purchaseOrderPdf = purchaseOrderDocument.Generate(request);
        request.PurchaseOrderPdf = purchaseOrderPdf;
        request.DocumentSha256 = PurchaseOrderDocumentService.CalculateSha256(purchaseOrderPdf);
        await NotifyWarehouseAdminsAsync(request.WarehouseId,
            "Purchase Request disetujui", $"{request.RequestNumber} disetujui; email supplier akan dikirim.", "success",
            "purchase_request", request.Id, $"/purchase-requests?purchaseRequestId={request.Id}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        await SendSupplierEmailAsync(request.Id);
        return Ok(await LoadDtoAsync(request.Id));
    }

    [HttpPost("{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, [FromBody] PurchaseDecisionRequest body)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.SuperAdmin) return Forbid();
        if (string.IsNullOrWhiteSpace(body.Reason))
            return BadRequest(new { reason = "Alasan penolakan wajib diisi." });

        await using var tx = await db.Database.BeginTransactionAsync();
        var request = await db.PurchaseRequests
            .Include(p => p.StockRequest).ThenInclude(s => s!.Items)
            .Include(p => p.StockRequestItem)
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (request is null) return NotFound();
        var claim = await db.PurchaseRequests
            .Where(p => p.Id == id && p.Status == WorkflowStatuses.PendingApproval)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Status, WorkflowStatuses.Approving));
        if (claim == 0)
            return Conflict(new { detail = "Purchase Request sudah diproses atau statusnya telah berubah." });

        var now = DateTime.UtcNow;
        request.Status = WorkflowStatuses.Rejected;
        request.ApprovalStatus = WorkflowStatuses.Rejected;
        request.ApproverId = user.Id;
        request.DecisionReason = body.Reason.Trim();
        request.RejectedAt = now;
        request.UpdatedAt = now;
        request.Approvals.Add(new PurchaseApproval
        {
            ApproverId = user.Id,
            Decision = "rejected",
            Reason = request.DecisionReason,
            CreatedAt = now
        });
        request.Logs.Add(new PurchaseRequestLog
        {
            UserId = user.Id,
            Action = "rejected",
            FromStatus = WorkflowStatuses.PendingApproval,
            ToStatus = WorkflowStatuses.Rejected,
            Detail = request.DecisionReason,
            CreatedAt = now
        });
        foreach (var requestLine in request.Lines)
            requestLine.ActiveReorderItemKey = null;
        if (request.RequestType == "spb_based")
        {
            if (request.StockRequest is null)
                return Conflict(new { detail = "SPB untuk Purchase Request tidak ditemukan." });
            var line = request.StockRequestItem
                ?? request.StockRequest.Items.FirstOrDefault(i => i.ItemId == request.ItemId);
            if (line is null) return Conflict(new { detail = "Rincian barang SPB tidak ditemukan." });
            var oldLineStatus = line.Status;
            line.Status = (line.AvailableQuantity ?? 0) > 0
                ? WorkflowStatuses.PartiallyAvailable
                : WorkflowStatuses.PurchaseRequired;
            line.UpdatedAt = now;
            request.StockRequest.Logs.Add(new StockRequestLog
            {
                UserId = user.Id,
                StockRequestItem = line,
                Action = "purchase_rejected",
                FromStatus = oldLineStatus,
                ToStatus = line.Status,
                Detail = $"Purchase Request {request.RequestNumber} ditolak: {request.DecisionReason}",
                CreatedAt = now
            });
            StockRequestsController.RefreshSummary(request.StockRequest);
            request.StockRequest.UpdatedAt = now;
            await NotifyWarehouseAdminsAsync(request.WarehouseId,
                "Purchase Request ditolak", $"{request.RequestNumber}: {request.DecisionReason}", "warning",
                "stock_request", request.StockRequestId, $"/stock-requests?spbId={request.StockRequestId}");
        }
        else
            await NotifyWarehouseAdminsAsync(request.WarehouseId,
                "Purchase Request ditolak", $"{request.RequestNumber}: {request.DecisionReason}", "warning",
                "purchase_request", request.Id, $"/purchase-requests?purchaseRequestId={request.Id}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(await LoadDtoAsync(id));
    }

    [HttpPost("{id:int}/retry-email")]
    public async Task<IActionResult> RetrySupplierEmail(int id)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role == Roles.WarehouseAdmin)
        {
            if (!user.WarehouseId.HasValue) return Forbid();
            var belongsToWarehouse = await db.PurchaseRequests.AnyAsync(p => p.Id == id && p.WarehouseId == user.WarehouseId.Value);
            if (!belongsToWarehouse) return NotFound();
        }
        else if (user.Role != Roles.SuperAdmin)
            return Forbid();

        var hasApprovedDocument = await db.PurchaseRequests.AnyAsync(p =>
            p.Id == id && p.ApprovalStatus == WorkflowStatuses.Approved
            && p.PurchaseOrderPdf != null && p.VerificationToken != null);
        if (!hasApprovedDocument)
            return Conflict(new { detail = "Dokumen PO digital yang disetujui tidak tersedia untuk dikirim ulang." });

        var sent = await SendSupplierEmailAsync(id);
        if (!sent) return Conflict(new { detail = "Email hanya dapat dikirim setelah approval, dan tidak sedang terkirim atau sudah terkirim." });
        return Ok(await LoadDtoAsync(id));
    }

    [HttpPost("{id:int}/receive")]
    public async Task<IActionResult> Receive(int id)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.WarehouseAdmin || !user.WarehouseId.HasValue) return Forbid();

        await using var tx = await db.Database.BeginTransactionAsync();
        var request = await db.PurchaseRequests
            .Include(p => p.StockRequest).ThenInclude(s => s!.Requester)
            .Include(p => p.StockRequest).ThenInclude(s => s!.Items)
            .Include(p => p.StockRequestItem)
            .Include(p => p.Lines).ThenInclude(line => line.Item)
            .FirstOrDefaultAsync(p => p.Id == id && p.WarehouseId == user.WarehouseId.Value);
        if (request is null) return NotFound();
        if (request.Status != WorkflowStatuses.Approved || request.EmailStatus != "sent")
            return Conflict(new { detail = "Purchase Request harus disetujui dan email supplier berhasil dikirim sebelum penerimaan." });

        if (request.RequestType == "maintenance"
            && request.MaintenancePlanId.HasValue
            && request.MaintenancePlanMaterialId.HasValue)
        {
            var claimMaintenance = await db.PurchaseRequests
                .Where(p => p.Id == id && p.Status == WorkflowStatuses.Approved && p.EmailStatus == "sent")
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Status, WorkflowStatuses.Receiving));
            if (claimMaintenance == 0)
                return Conflict(new { detail = "Purchase Request telah diproses atau statusnya telah berubah." });

            var receivedQuantity = request.RequestedQuantity;
            var item = await db.InventoryItems.FirstOrDefaultAsync(i =>
                i.Id == request.ItemId && i.WarehouseId == request.WarehouseId);
            if (item is null)
                return Conflict(new { detail = "Item persediaan untuk Maintenance Plan tidak tersedia." });
            if ((long)item.Quantity + receivedQuantity > int.MaxValue)
                return Conflict(new { detail = "Jumlah stok melebihi batas sistem." });

            item.Quantity += receivedQuantity;
            item.UpdatedAt = DateTime.UtcNow;
            db.StockMovements.Add(new StockMovement
            {
                ItemId = item.Id,
                MovementType = "in",
                Quantity = receivedQuantity,
                Change = receivedQuantity,
                BalanceAfter = item.Quantity,
                Reference = request.RequestNumber,
                Notes = $"Penerimaan barang untuk Maintenance Plan #{request.MaintenancePlanId}.",
                CreatedById = user.Id,
                CreatedAt = DateTime.UtcNow
            });

            var material = await db.MaintenancePlanMaterials
                .FirstOrDefaultAsync(m => m.Id == request.MaintenancePlanMaterialId.Value);
            if (material is not null)
            {
                material.ReceivedQuantity += receivedQuantity;
                var maintenanceRemaining = material.QuantityRequired - material.AllocatedQuantity - material.ReceivedQuantity;
                material.MaterialStatus = maintenanceRemaining <= 0 ? "fully_allocated" : "partially_received";
            }
            request.Status = WorkflowStatuses.Received;
            request.ReceivedAt = DateTime.UtcNow;
            request.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();

            await NotifyUserAsync(request.RequestedById, request.WarehouseId,
                "Material Maintenance diterima",
                $"{request.RequestNumber}: {receivedQuantity} {request.Unit} {request.ItemName} telah diterima.",
                "success", "maintenance_plan", request.MaintenancePlanId, "/maintenance");
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(await LoadDtoAsync(id));
        }

        if (request.RequestType == "stock_reorder")
        {
            if (request.Lines.Count == 0)
                return Conflict(new { detail = "Detail barang reorder tidak tersedia." });
            var claimReorder = await db.PurchaseRequests
                .Where(p => p.Id == id && p.Status == WorkflowStatuses.Approved && p.EmailStatus == "sent")
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Status, WorkflowStatuses.Receiving));
            if (claimReorder == 0)
                return Conflict(new { detail = "Purchase Request telah diproses atau statusnya telah berubah." });

            var reorderItemIds = request.Lines.Where(line => line.ItemId.HasValue)
                .Select(line => line.ItemId!.Value).ToArray();
            if (reorderItemIds.Length != request.Lines.Count)
                return Conflict(new { detail = "Item persediaan untuk salah satu barang reorder tidak tersedia." });
            var reorderInventory = await db.InventoryItems
                .Where(item => reorderItemIds.Contains(item.Id) && item.WarehouseId == request.WarehouseId)
                .ToDictionaryAsync(item => item.Id);
            if (reorderInventory.Count != request.Lines.Count)
                return Conflict(new { detail = "Satu atau lebih item reorder tidak tersedia di warehouse ini." });
            foreach (var reorderLine in request.Lines)
            {
                var item = reorderInventory[reorderLine.ItemId!.Value];
                if (reorderLine.MaxStock > 0 && (long)item.Quantity + reorderLine.RequestedQuantity > reorderLine.MaxStock)
                    return Conflict(new { detail = $"Penerimaan {reorderLine.ItemName} akan melampaui Maximum Stock; periksa stok aktual." });
                if ((long)item.Quantity + reorderLine.RequestedQuantity > int.MaxValue)
                    return Conflict(new { detail = $"Jumlah stok {reorderLine.ItemName} melampaui batas sistem." });
            }

            var reorderReceivedAt = DateTime.UtcNow;
            foreach (var reorderLine in request.Lines)
            {
                var item = reorderInventory[reorderLine.ItemId!.Value];
                item.Quantity += reorderLine.RequestedQuantity;
                item.UpdatedAt = reorderReceivedAt;
                reorderLine.ActiveReorderItemKey = null;
                db.StockMovements.Add(new StockMovement
                {
                    ItemId = item.Id,
                    MovementType = "in",
                    Quantity = reorderLine.RequestedQuantity,
                    Change = reorderLine.RequestedQuantity,
                    BalanceAfter = item.Quantity,
                    Reference = request.RequestNumber,
                    Notes = "Penerimaan barang dari Purchase Request reorder.",
                    CreatedById = user.Id,
                    CreatedAt = reorderReceivedAt
                });
                request.Logs.Add(new PurchaseRequestLog
                {
                    UserId = user.Id,
                    Action = "stock_received",
                    FromStatus = WorkflowStatuses.Approved,
                    ToStatus = WorkflowStatuses.Received,
                    Detail = $"Diterima {reorderLine.RequestedQuantity} {reorderLine.Unit} {reorderLine.ItemName}.",
                    CreatedAt = reorderReceivedAt
                });
            }
            request.Status = WorkflowStatuses.Received;
            request.ReceivedAt = reorderReceivedAt;
            request.UpdatedAt = reorderReceivedAt;
            await NotifyUserAsync(request.RequestedById, request.WarehouseId,
                "Purchase Request reorder diterima",
                $"{request.RequestNumber}: {request.Lines.Count} jenis barang telah diterima dan dicatat ke stok.",
                "success", "purchase_request", request.Id, $"/purchase-requests?purchaseRequestId={request.Id}");
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(await LoadDtoAsync(id));
        }

        if (request.RequestType != "spb_based" || request.StockRequest is null)
            return Conflict(new { detail = "SPB untuk Purchase Request tidak ditemukan." });
        if (!request.ItemId.HasValue)
            return Conflict(new { detail = "Item persediaan untuk Purchase Request ini tidak tersedia." });

        var claim = await db.PurchaseRequests
            .Where(p => p.Id == id && p.Status == WorkflowStatuses.Approved && p.EmailStatus == "sent")
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Status, WorkflowStatuses.Receiving));
        if (claim == 0)
            return Conflict(new { detail = "Purchase Request telah diproses atau statusnya telah berubah." });

        var stockChange = await db.InventoryItems
            .Where(i => i.Id == request.ItemId.Value && i.WarehouseId == request.WarehouseId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(i => i.Quantity, i => i.Quantity + request.ShortageQuantity)
                .SetProperty(i => i.UpdatedAt, DateTime.UtcNow));
        if (stockChange == 0)
            return Conflict(new { detail = "Item persediaan untuk Purchase Request ini tidak tersedia." });

        var balance = await db.InventoryItems.Where(i => i.Id == request.ItemId.Value).Select(i => i.Quantity).FirstAsync();
        var now = DateTime.UtcNow;
        request.Status = WorkflowStatuses.Received;
        request.ReceivedAt = now;
        request.UpdatedAt = now;
        request.Logs.Add(new PurchaseRequestLog
        {
            UserId = user.Id,
            Action = "stock_received",
            FromStatus = WorkflowStatuses.Approved,
            ToStatus = WorkflowStatuses.Received,
            Detail = $"Diterima {request.ShortageQuantity} {request.Unit}.",
            CreatedAt = now
        });
        var line = request.StockRequestItem ?? request.StockRequest.Items.FirstOrDefault(i => i.ItemId == request.ItemId);
        if (line is null) return Conflict(new { detail = "Rincian barang SPB tidak ditemukan." });
        var lineOldStatus = line.Status;
        var remaining = line.RequestedQuantity - line.HandedOverQuantity;
        line.AvailableQuantity = balance;
        line.ShortageQuantity = Math.Max(0, remaining - balance);
        line.Status = balance >= remaining
            ? WorkflowStatuses.StockReceived
            : balance > 0 ? WorkflowStatuses.PartiallyAvailable : WorkflowStatuses.PurchaseRequired;
        line.UpdatedAt = now;
        StockRequestsController.RefreshSummary(request.StockRequest);
        request.StockRequest.UpdatedAt = now;
        request.StockRequest.Logs.Add(new StockRequestLog
        {
            UserId = user.Id,
            StockRequestItem = line,
            Action = "purchase_received",
            FromStatus = lineOldStatus,
            ToStatus = line.Status,
            Detail = $"{request.RequestNumber} diterima; {line.ItemName} stok sekarang {balance} {line.Unit}.",
            CreatedAt = now
        });
        db.StockMovements.Add(new StockMovement
        {
            ItemId = request.ItemId.Value,
            MovementType = "in",
            Quantity = request.ShortageQuantity,
            Change = request.ShortageQuantity,
            BalanceAfter = balance,
            Reference = request.RequestNumber,
            Notes = "Penerimaan barang dari Purchase Request.",
            CreatedById = user.Id,
            CreatedAt = now
        });
        await NotifyUserAsync(request.StockRequest.RequesterId, request.WarehouseId,
            "Barang purchase request diterima",
            $"{request.RequestNumber}: {request.ShortageQuantity} {request.Unit} diterima. SPB {request.StockRequest.RequestNumber} dapat diproses.",
            "success", "stock_request", request.StockRequestId, $"/stock-requests?spbId={request.StockRequestId}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(await LoadDtoAsync(id));
    }

    private User? _currentUser;

    private async Task<User?> CurrentUserAsync()
    {
        _currentUser ??= await db.Users.FirstOrDefaultAsync(u =>
            u.Id == ControllerHelper.GetUserId(User) && u.IsActive);
        return _currentUser;
    }

    private async Task<bool> SendSupplierEmailAsync(int id)
    {
        var claim = await db.PurchaseRequests
            .Where(p => p.Id == id
                && p.Status == WorkflowStatuses.Approved
                && p.PurchaseOrderPdf != null
                && p.DocumentSha256 != null
                && (p.EmailStatus == "pending" || p.EmailStatus == "failed"))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.EmailStatus, "sending")
                .SetProperty(p => p.UpdatedAt, DateTime.UtcNow));
        if (claim == 0) return false;

        var request = await db.PurchaseRequests
            .Include(p => p.Warehouse)
            .Include(p => p.StockRequest).ThenInclude(s => s!.Items)
            .Include(p => p.StockRequestItem)
            .FirstAsync(p => p.Id == id);
        var attemptedAt = DateTime.UtcNow;
        var emailLog = new SupplierEmailLog
        {
            Recipient = request.SupplierEmail,
            Status = "sending",
            AttemptedAt = attemptedAt
        };
        request.EmailLogs.Add(emailLog);
        await db.SaveChangesAsync();

        try
        {
            if (request.PurchaseOrderPdf is null || string.IsNullOrWhiteSpace(request.DocumentSha256)
                || !string.Equals(
                    PurchaseOrderDocumentService.CalculateSha256(request.PurchaseOrderPdf),
                    request.DocumentSha256,
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Dokumen Purchase Order digital tidak tersedia atau integritasnya tidak valid.");
            await supplierEmail.SendPurchaseRequestAsync(request, request.PurchaseOrderPdf);
            var sentAt = DateTime.UtcNow;
            request.EmailStatus = "sent";
            if (request.MaintenancePlanMaterialId.HasValue)
            {
                var maintenanceMaterial = await db.MaintenancePlanMaterials
                    .FirstOrDefaultAsync(m => m.Id == request.MaintenancePlanMaterialId.Value);
                if (maintenanceMaterial is not null)
                    maintenanceMaterial.MaterialStatus = "po_created";
            }
            request.EmailError = string.Empty;
            request.EmailSentAt = sentAt;
            request.UpdatedAt = sentAt;
            emailLog.Status = "sent";
            emailLog.SentAt = sentAt;
            if (request.RequestType == "spb_based")
            {
                if (request.StockRequest is null)
                    throw new InvalidDataException("SPB untuk Purchase Request tidak ditemukan.");
                var line = request.StockRequestItem
                    ?? request.StockRequest.Items.FirstOrDefault(i => i.ItemId == request.ItemId);
                if (line is null) throw new InvalidDataException("Rincian barang SPB tidak ditemukan.");
                var oldLineStatus = line.Status;
                line.Status = WorkflowStatuses.WaitingForDelivery;
                line.UpdatedAt = sentAt;
                StockRequestsController.RefreshSummary(request.StockRequest);
                request.StockRequest.UpdatedAt = sentAt;
                request.StockRequest.Logs.Add(new StockRequestLog
                {
                    StockRequestItem = line,
                    Action = "supplier_email_sent",
                    FromStatus = oldLineStatus,
                    ToStatus = line.Status,
                    Detail = $"Email PO {request.RequestNumber} berhasil dikirim ke supplier.",
                    CreatedAt = sentAt
                });
            }
            await NotifyWarehouseAdminsAsync(request.WarehouseId,
                "Email PO terkirim", $"{request.RequestNumber} berhasil dikirim ke {request.SupplierEmail}.", "success",
                "purchase_request", request.Id, $"/purchase-requests?purchaseRequestId={request.Id}");
            var notificationUserId = request.StockRequest?.RequesterId ?? request.RequestedById;
            var notificationEntity = request.RequestType == "spb_based" ? "stock_request" : "purchase_request";
            var notificationEntityId = request.RequestType == "spb_based" ? request.StockRequestId : request.Id;
            var notificationTarget = request.RequestType == "spb_based"
                ? $"/stock-requests?spbId={request.StockRequestId}"
                : $"/purchase-requests?purchaseRequestId={request.Id}";
            await NotifyUserAsync(notificationUserId, request.WarehouseId,
                "Purchase Request dikirim ke supplier", $"{request.RequestNumber} telah dikirim ke supplier.", "info",
                notificationEntity, notificationEntityId, notificationTarget);
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException or TimeoutException)
        {
            var failedAt = DateTime.UtcNow;
            var error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
            request.EmailStatus = "failed";
            request.EmailError = error;
            request.UpdatedAt = failedAt;
            emailLog.Status = "failed";
            emailLog.ErrorMessage = error;
            if (request.RequestType == "spb_based")
            {
                if (request.StockRequest is null)
                    throw new InvalidDataException("SPB untuk Purchase Request tidak ditemukan.");
                var line = request.StockRequestItem
                    ?? request.StockRequest.Items.FirstOrDefault(i => i.ItemId == request.ItemId);
                if (line is null) throw new InvalidDataException("Rincian barang SPB tidak ditemukan.");
                var oldLineStatus = line.Status;
                line.Status = WorkflowStatuses.SupplierEmailFailed;
                line.UpdatedAt = failedAt;
                StockRequestsController.RefreshSummary(request.StockRequest);
                request.StockRequest.UpdatedAt = failedAt;
                request.StockRequest.Logs.Add(new StockRequestLog
                {
                    StockRequestItem = line,
                    Action = "supplier_email_failed",
                    FromStatus = oldLineStatus,
                    ToStatus = line.Status,
                    Detail = error,
                    CreatedAt = failedAt
                });
            }
            await NotifyWarehouseAdminsAsync(request.WarehouseId,
                "Email PO gagal", $"{request.RequestNumber}: {error}", "warning",
                "purchase_request", request.Id, $"/purchase-requests?purchaseRequestId={request.Id}");
            await db.SaveChangesAsync();
        }

        return true;
    }

    private IQueryable<PurchaseRequest> QueryWithDetails(IQueryable<PurchaseRequest> query) => query
        .Include(p => p.StockRequest).ThenInclude(s => s!.Requester)
        .Include(p => p.StockRequestItem)
        .Include(p => p.Lines).ThenInclude(line => line.Item)
        .Include(p => p.RequestedBy)
        .Include(p => p.Warehouse)
        .Include(p => p.Approver)
        .Include(p => p.Approvals).ThenInclude(a => a.Approver)
        .Include(p => p.Logs).ThenInclude(l => l.User)
        .Include(p => p.EmailLogs);

    private async Task<PurchaseRequestDto> LoadDtoAsync(int id) =>
        ToDto(await QueryWithDetails(db.PurchaseRequests).FirstAsync(p => p.Id == id));

    private async Task NotifySuperAdminsAsync(
        int warehouseId,
        string title,
        string message,
        string level,
        string? relatedEntityType = null,
        int? relatedEntityId = null,
        string? targetUrl = null)
    {
        var ids = await db.Users
            .Where(user => user.IsActive && user.Role == Roles.SuperAdmin)
            .Select(user => user.Id)
            .ToListAsync();
        db.Notifications.AddRange(ids.Select(id => new Notification
        {
            UserId = id,
            WarehouseId = warehouseId,
            Title = title,
            Message = message,
            Level = level,
            CreatedAt = DateTime.UtcNow,
            RelatedEntityType = relatedEntityType,
            RelatedEntityId = relatedEntityId,
            TargetUrl = targetUrl
        }));
    }

    private static bool IsReorderEligible(InventoryItem item)
    {
        var hasStockRule = item.MinStock > 0 || item.NormalStock > 0 || item.MaxStock > 0
            || item.ReorderLevel > 0 || item.ReorderQuantity > 0;
        var trigger = item.ReorderLevel > 0 ? item.ReorderLevel : item.MinStock;
        return hasStockRule && item.Quantity <= trigger
            && (item.MaxStock <= 0 || item.Quantity < item.MaxStock);
    }

    private static int RecommendedReorderQuantity(InventoryItem item)
    {
        if (item.Quantity == int.MaxValue) return 0;
        var targetStock = item.NormalStock > item.Quantity
            ? item.NormalStock
            : Math.Max(item.MinStock, item.Quantity + 1);
        var recommended = item.ReorderQuantity > 0
            ? item.ReorderQuantity
            : Math.Max(1, targetStock - item.Quantity);
        if (item.MaxStock > 0)
            recommended = Math.Min(recommended, item.MaxStock - item.Quantity);
        return Math.Max(0, recommended);
    }

    private async Task NotifyWarehouseAdminsAsync(
        int warehouseId,
        string title,
        string message,
        string level,
        string? relatedEntityType = null,
        int? relatedEntityId = null,
        string? targetUrl = null)
    {
        var ids = await db.Users
            .Where(u => u.IsActive && u.Role == Roles.WarehouseAdmin && u.WarehouseId == warehouseId)
            .Select(u => u.Id).ToListAsync();
        db.Notifications.AddRange(ids.Select(id => new Notification
        {
            UserId = id,
            WarehouseId = warehouseId,
            Title = title,
            Message = message,
            Level = level,
            CreatedAt = DateTime.UtcNow,
            RelatedEntityType = relatedEntityType,
            RelatedEntityId = relatedEntityId,
            TargetUrl = targetUrl
        }));
    }

    private async Task NotifyUserAsync(
        int userId,
        int warehouseId,
        string title,
        string message,
        string level,
        string? relatedEntityType = null,
        int? relatedEntityId = null,
        string? targetUrl = null)
    {
        db.Notifications.Add(new Notification
        {
            UserId = userId,
            WarehouseId = warehouseId,
            Title = title,
            Message = message,
            Level = level,
            CreatedAt = DateTime.UtcNow,
            RelatedEntityType = relatedEntityType,
            RelatedEntityId = relatedEntityId,
            TargetUrl = targetUrl
        });
        await Task.CompletedTask;
    }

    internal static PurchaseRequestDto ToDto(PurchaseRequest request) => new()
    {
        Id = request.Id,
        RequestNumber = request.RequestNumber,
        StockRequest = request.StockRequestId,
        StockRequestItem = request.StockRequestItemId,
        StockRequestNumber = request.StockRequest?.RequestNumber ?? string.Empty,
        RequestType = request.RequestType,
        RequestedBy = request.RequestedById,
        RequestedByName = request.RequestedBy.DisplayName,
        Warehouse = request.WarehouseId,
        WarehouseName = request.Warehouse.Name,
        Item = request.ItemId,
        ItemName = request.ItemName,
        ItemSku = request.ItemSku,
        Unit = request.Unit,
        RequestedQuantity = request.RequestedQuantity,
        AvailableQuantity = request.AvailableQuantity,
        ShortageQuantity = request.ShortageQuantity,
        SupplierName = request.SupplierName,
        SupplierEmail = request.SupplierEmail,
        EstimatedPrice = request.EstimatedPrice,
        ItemCount = request.Lines.Count > 0 ? request.Lines.Count : 1,
        TotalEstimatedAmount = request.Lines.Count == 0
            ? request.EstimatedPrice * request.RequestedQuantity
            : request.Lines.All(line => line.EstimatedUnitPrice.HasValue)
                ? request.Lines.Sum(line => line.EstimatedUnitPrice!.Value * line.RequestedQuantity)
                : null,
        RequestDate = request.CreatedAt,
        Reason = request.Reason,
        Notes = request.Notes,
        Status = request.Status,
        Approver = request.ApproverId,
        ApproverName = request.Approver?.DisplayName,
        DecisionReason = request.DecisionReason,
        EmailStatus = request.EmailStatus,
        EmailError = request.EmailError,
        ApprovedByName = request.ApprovedByName,
        ApprovalStatus = request.ApprovalStatus,
        PurchaseOrderDocumentAvailable = request.PurchaseOrderPdf is not null,
        CreatedAt = request.CreatedAt,
        UpdatedAt = request.UpdatedAt,
        ApprovedAt = request.ApprovedAt,
        RejectedAt = request.RejectedAt,
        EmailSentAt = request.EmailSentAt,
        ReceivedAt = request.ReceivedAt,
        Items = request.Lines.OrderBy(line => line.Id).Select(line => new PurchaseRequestLineDto
        {
            Id = line.Id,
            Item = line.ItemId,
            ItemName = line.ItemName,
            ItemSku = line.ItemSku,
            Category = line.Category,
            Unit = line.Unit,
            CurrentStock = line.CurrentStock,
            MinStock = line.MinStock,
            NormalStock = line.NormalStock,
            MaxStock = line.MaxStock,
            ReorderLevel = line.ReorderLevel,
            ReorderQuantity = line.ReorderQuantity,
            RequestedQuantity = line.RequestedQuantity,
            SupplierName = line.SupplierName,
            SupplierEmail = line.SupplierEmail,
            EstimatedUnitPrice = line.EstimatedUnitPrice
        }).ToList(),
        Approvals = request.Approvals.OrderBy(a => a.CreatedAt).Select(a => new PurchaseApprovalDto
        {
            Id = a.Id,
            Decision = a.Decision,
            Reason = a.Reason,
            ApproverName = a.Approver.DisplayName,
            CreatedAt = a.CreatedAt
        }).ToList(),
        Logs = request.Logs.OrderBy(l => l.CreatedAt).Select(l => new PurchaseRequestLogDto
        {
            Id = l.Id,
            Action = l.Action,
            FromStatus = l.FromStatus,
            ToStatus = l.ToStatus,
            Detail = l.Detail,
            UserName = l.User?.DisplayName,
            CreatedAt = l.CreatedAt
        }).ToList(),
        EmailLogs = request.EmailLogs.OrderBy(e => e.AttemptedAt).Select(e => new SupplierEmailLogDto
        {
            Id = e.Id,
            Recipient = e.Recipient,
            Status = e.Status,
            ErrorMessage = e.ErrorMessage,
            AttemptedAt = e.AttemptedAt,
            SentAt = e.SentAt
        }).ToList()
    };
}
