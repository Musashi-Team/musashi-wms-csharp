using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/stock-requests")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class StockRequestsController(WmsDbContext db, IConfiguration configuration) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        var query = db.StockRequests.AsQueryable();
        if (user.Role == Roles.WarehouseStaff)
            query = query.Where(r => r.RequesterId == user.Id);
        else if (user.Role == Roles.WarehouseAdmin)
        {
            if (!user.WarehouseId.HasValue) return Forbid();
            query = query.Where(r => r.WarehouseId == user.WarehouseId.Value);
        }
        else if (user.Role != Roles.SuperAdmin)
            return Forbid();

        var requests = await query
            .Include(r => r.Requester)
            .Include(r => r.Warehouse).ThenInclude(w => w.Plant)
            .Include(r => r.ProcessedBy)
            .Include(r => r.Items)
            .Include(r => r.Logs).ThenInclude(l => l.User)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
        return Ok(requests.Select(ToDto));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        var query = QueryWithDetails().Where(r => r.Id == id);
        if (user.Role == Roles.WarehouseAdmin)
            query = user.WarehouseId.HasValue ? query.Where(r => r.WarehouseId == user.WarehouseId.Value) : query.Where(_ => false);
        else if (user.Role == Roles.WarehouseStaff)
            query = query.Where(r => r.RequesterId == user.Id);
        else if (user.Role != Roles.SuperAdmin)
            return Forbid();
        var request = await query.FirstOrDefaultAsync();
        return request is null ? NotFound() : Ok(ToDto(request));
    }

    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> DownloadPdf(int id)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role is not (Roles.WarehouseStaff or Roles.WarehouseAdmin or Roles.SuperAdmin)) return Forbid();
        var query = QueryWithDetails().Where(r => r.Id == id);
        if (user.Role == Roles.WarehouseAdmin)
            query = user.WarehouseId.HasValue ? query.Where(r => r.WarehouseId == user.WarehouseId.Value) : query.Where(_ => false);
        else if (user.Role == Roles.WarehouseStaff)
            query = query.Where(r => r.RequesterId == user.Id);
        var request = await query.FirstOrDefaultAsync();
        if (request is null) return NotFound();

        QuestPDF.Settings.License = LicenseType.Community;
        using var logoStream = typeof(StockRequestsController).Assembly
            .GetManifestResourceStream("MusashiWms.Api.Assets.musashi_logo_h.png");
        if (logoStream is null) throw new InvalidOperationException("Logo MUSASHI untuk PDF tidak ditemukan.");
        using var memory = new MemoryStream();
        await logoStream.CopyToAsync(memory);
        var logo = memory.ToArray();
        var companyName = configuration["PurchaseOrder:CompanyName"]?.Trim();
        if (string.IsNullOrWhiteSpace(companyName))
            companyName = "MUSASHI";
        var doc = Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(style => style.FontSize(9));
                page.Header().Row(row =>
                {
                    row.ConstantItem(120).Height(42).Image(logo).FitArea();
                    row.RelativeItem().Column(column =>
                    {
                        column.Item().AlignRight().Text(companyName).FontSize(11).Bold();
                        column.Item().AlignRight().Text("SURAT PERMINTAAN BARANG").FontSize(15).Bold();
                        column.Item().AlignRight().Text(request.RequestNumber).FontSize(11).FontColor(Colors.Grey.Darken2);
                    });
                });
                page.Content().PaddingTop(20).Column(column =>
                {
                    column.Spacing(12);
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });
                        AddPdfMetaCell(table, "Warehouse", request.Warehouse.Name);
                        if (!string.IsNullOrWhiteSpace(request.Warehouse.Plant?.Address))
                            AddPdfMetaCell(table, "Alamat Plant", request.Warehouse.Plant.Address);
                        AddPdfMetaCell(table, "Pemohon", request.Requester.DisplayName);
                        AddPdfMetaCell(table, "Departemen / Lokasi", request.DepartmentOrLocation);
                        AddPdfMetaCell(table, "Tanggal", TimeHelper.ToLocal(request.CreatedAt).ToString("dd MMM yyyy HH:mm"));
                        AddPdfMetaCell(table, "Status", request.Status.Replace('_', ' '));
                    });
                    column.Item().Text("Rincian Barang").FontSize(11).Bold();
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(1.5f);
                            columns.RelativeColumn(1.2f);
                            columns.RelativeColumn(1.2f);
                            columns.RelativeColumn(1.3f);
                            columns.RelativeColumn(1.5f);
                        });
                        table.Header(header =>
                        {
                            foreach (var title in new[] { "Barang", "SKU", "Diminta", "Diserahkan", "Status", "Kekurangan" })
                                header.Cell().Background("#FDECED").Border(0.5f).BorderColor("#D9DCE1").Padding(5)
                                    .Text(title).Bold();
                        });
                        foreach (var item in request.Items.OrderBy(i => i.Id))
                        {
                            var shortage = item.ShortageQuantity ?? 0;
                            PdfCell(table, item.ItemName);
                            PdfCell(table, item.ItemSku);
                            PdfCell(table, $"{item.RequestedQuantity} {item.Unit}");
                            PdfCell(table, $"{item.HandedOverQuantity} {item.Unit}");
                            PdfCell(table, item.Status.Replace('_', ' '));
                            PdfCell(table, $"{shortage} {item.Unit}");
                        }
                    });
                    if (!string.IsNullOrWhiteSpace(request.Reason))
                    {
                        column.Item().Text("Alasan").FontSize(10).Bold();
                        column.Item().Text(request.Reason);
                    }
                    if (!string.IsNullOrWhiteSpace(request.Notes))
                    {
                        column.Item().Text("Catatan Pemohon").FontSize(10).Bold();
                        column.Item().Text(request.Notes);
                    }

                    var adminNotes = request.Logs
                        .Where(log => log.User?.Role == Roles.WarehouseAdmin && !string.IsNullOrWhiteSpace(log.Detail))
                        .OrderBy(log => log.CreatedAt)
                        .Select(log => $"{TimeHelper.ToLocal(log.CreatedAt):dd MMM yyyy HH:mm} — {log.User!.DisplayName}: {log.Detail}")
                        .ToList();
                    if (adminNotes.Count > 0)
                    {
                        column.Item().Text("Catatan Warehouse Admin").FontSize(10).Bold();
                        column.Item().Column(notes =>
                        {
                            notes.Spacing(3);
                            foreach (var note in adminNotes)
                                notes.Item().Text(note);
                        });
                    }

                    column.Item().PaddingTop(20).ShowEntire().Row(signatures =>
                    {
                        AddSignatureCell(signatures, "Pemohon", request.Requester.DisplayName);
                        signatures.ConstantItem(12);
                        AddSignatureCell(signatures, "Warehouse Admin", request.ProcessedBy?.DisplayName ?? "Belum diproses");
                    });
                });
                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span($"{companyName}  •  ");
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        });
        return File(doc.GeneratePdf(), "application/pdf", $"SPB_{request.RequestNumber}.pdf");
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] StockRequestCreateRequest body)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.WarehouseStaff || !user.WarehouseId.HasValue) return Forbid();
        if (string.IsNullOrWhiteSpace(body.DepartmentOrLocation) || body.DepartmentOrLocation.Trim().Length > 160)
            return BadRequest(new { department_or_location = "Departemen/lokasi wajib diisi (maksimal 160 karakter)." });
        if (string.IsNullOrWhiteSpace(body.Reason))
            return BadRequest(new { reason = "Alasan permintaan wajib diisi." });

        var requestedItems = body.Items is { Count: > 0 }
            ? body.Items
            : body.Item > 0 && body.Quantity > 0
                ? [new StockRequestItemCreateRequest { Item = body.Item, Quantity = body.Quantity }]
                : [];
        if (requestedItems.Count == 0 || requestedItems.Count > 50
            || requestedItems.Any(i => i.Item <= 0 || i.Quantity <= 0)
            || requestedItems.Select(i => i.Item).Distinct().Count() != requestedItems.Count)
            return BadRequest(new { items = "SPB harus berisi 1-50 barang unik dengan jumlah lebih dari 0." });
        var requestedTotal = requestedItems.Sum(i => (long)i.Quantity);
        if (requestedTotal > int.MaxValue)
            return BadRequest(new { items = "Total jumlah barang terlalu besar." });

        var itemIds = requestedItems.Select(i => i.Item).ToArray();
        var inventoryItems = await db.InventoryItems
            .AsNoTracking()
            .Where(i => itemIds.Contains(i.Id) && i.WarehouseId == user.WarehouseId.Value)
            .ToDictionaryAsync(i => i.Id);
        if (inventoryItems.Count != itemIds.Length)
            return BadRequest(new { items = "Satu atau lebih barang tidak ditemukan pada warehouse akun Anda." });

        var now = DateTime.UtcNow;
        var firstItem = inventoryItems[requestedItems[0].Item];
        var request = new StockRequest
        {
            RequestNumber = $"SR-{now:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            RequesterId = user.Id,
            WarehouseId = user.WarehouseId.Value,
            DepartmentOrLocation = body.DepartmentOrLocation.Trim(),
            ItemId = firstItem.Id,
            ItemName = firstItem.Name,
            ItemSku = firstItem.Sku,
            Unit = firstItem.Unit,
            RequestedQuantity = (int)requestedTotal,
            Reason = body.Reason.Trim(),
            Notes = body.Notes?.Trim() ?? string.Empty,
            Status = WorkflowStatuses.PendingWarehouseAdmin,
            CreatedAt = now,
            UpdatedAt = now
        };
        foreach (var requestedItem in requestedItems)
        {
            var item = inventoryItems[requestedItem.Item];
            request.Items.Add(new StockRequestItem
            {
                ItemId = item.Id,
                ItemName = item.Name,
                ItemSku = item.Sku,
                Unit = item.Unit,
                RequestedQuantity = requestedItem.Quantity,
                Status = WorkflowStatuses.PendingWarehouseAdmin,
                CreatedAt = now,
                UpdatedAt = now
            });
        }
        request.Logs.Add(new StockRequestLog
        {
            UserId = user.Id,
            Action = "created",
            ToStatus = request.Status,
            Detail = $"SPB dibuat dengan {requestedItems.Count} jenis barang.",
            CreatedAt = now
        });
        db.StockRequests.Add(request);
        await db.SaveChangesAsync();
        await NotifyWarehouseAdminsAsync(user.WarehouseId.Value,
            "SPB baru", $"{request.RequestNumber}: {requestedItems.Count} jenis barang diajukan.",
            "info", "stock_request", request.Id, $"/stock-requests?spbId={request.Id}");
        await db.SaveChangesAsync();

        var result = await QueryWithDetails().FirstAsync(r => r.Id == request.Id);
        return StatusCode(StatusCodes.Status201Created, ToDto(result));
    }

    [HttpPost("{id:int}/check-stock")]
    public async Task<IActionResult> CheckStock(int id)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.WarehouseAdmin || !user.WarehouseId.HasValue) return Forbid();

        await using var tx = await db.Database.BeginTransactionAsync();
        var request = await db.StockRequests
            .Include(r => r.Requester)
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.Id == id && r.WarehouseId == user.WarehouseId.Value);
        if (request is null) return NotFound();
        var eligible = request.Items.Where(i => i.Status is WorkflowStatuses.PendingWarehouseAdmin
            or WorkflowStatuses.CheckingStock or WorkflowStatuses.PartiallyAvailable
            or WorkflowStatuses.PurchaseRequired or WorkflowStatuses.StockReceived).ToList();
        if (eligible.Count == 0)
            return Conflict(new { detail = "Tidak ada barang pada SPB ini yang dapat diperiksa saat ini." });

        var oldStatus = request.Status;
        var now = DateTime.UtcNow;
        foreach (var line in eligible)
        {
            if (!line.ItemId.HasValue)
                return Conflict(new { detail = $"Item persediaan untuk {line.ItemName} tidak tersedia." });
            var item = await db.InventoryItems.AsNoTracking().FirstOrDefaultAsync(i =>
                i.Id == line.ItemId.Value && i.WarehouseId == request.WarehouseId);
            if (item is null)
                return Conflict(new { detail = $"Item persediaan untuk {line.ItemName} tidak tersedia." });

            var remaining = line.RequestedQuantity - line.HandedOverQuantity;
            var shortage = Math.Max(0, remaining - item.Quantity);
            var lineOldStatus = line.Status;
            line.AvailableQuantity = item.Quantity;
            line.ShortageQuantity = shortage;
            line.Status = shortage == 0
                ? WorkflowStatuses.CheckingStock
                : item.Quantity > 0 ? WorkflowStatuses.PartiallyAvailable : WorkflowStatuses.PurchaseRequired;
            line.CheckedAt = now;
            line.UpdatedAt = now;
            request.Logs.Add(new StockRequestLog
            {
                UserId = user.Id,
                StockRequestItem = line,
                Action = "stock_checked",
                FromStatus = lineOldStatus,
                ToStatus = line.Status,
                Detail = $"{line.ItemName}: tersedia {item.Quantity} {line.Unit}; kekurangan {shortage}.",
                CreatedAt = now
            });
        }
        RefreshSummary(request);
        request.ProcessedById = user.Id;
        request.CheckedAt = now;
        request.UpdatedAt = now;
        request.Logs.Add(new StockRequestLog
        {
            UserId = user.Id,
            Action = "stock_checked",
            FromStatus = oldStatus,
            ToStatus = request.Status,
            Detail = $"Pemeriksaan stok selesai untuk {eligible.Count} jenis barang.",
            CreatedAt = now
        });
        await db.SaveChangesAsync();
        await NotifyUserAsync(request.RequesterId, request.WarehouseId,
            "Pemeriksaan stok selesai", $"{request.RequestNumber}: pemeriksaan {eligible.Count} jenis barang selesai.",
            "info", "stock_request", request.Id, $"/stock-requests?spbId={request.Id}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(ToDto(await QueryWithDetails().FirstAsync(r => r.Id == id)));
    }

    [HttpPost("{id:int}/ready")]
    public Task<IActionResult> MarkReady(int id) => MarkReadyCore(id, null);

    [HttpPost("{id:int}/items/{itemId:int}/ready")]
    public Task<IActionResult> MarkItemReady(int id, int itemId) => MarkReadyCore(id, itemId);

    private async Task<IActionResult> MarkReadyCore(int id, int? itemId)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.WarehouseAdmin || !user.WarehouseId.HasValue) return Forbid();

        var request = await QueryWithDetails().FirstOrDefaultAsync(r =>
            r.Id == id && r.WarehouseId == user.WarehouseId.Value);
        if (request is null) return NotFound();
        var eligible = request.Items.Where(i => (!itemId.HasValue || i.Id == itemId.Value)
            && i.Status is WorkflowStatuses.CheckingStock or WorkflowStatuses.PartiallyAvailable
                or WorkflowStatuses.PurchaseRequired or WorkflowStatuses.StockReceived).ToList();
        if (eligible.Count == 0)
            return Conflict(new { detail = "Tidak ada barang yang siap diserahkan pada status saat ini." });

        var now = DateTime.UtcNow;
        var prepared = 0;
        foreach (var line in eligible)
        {
            if (!line.ItemId.HasValue)
                return Conflict(new { detail = $"Item persediaan untuk {line.ItemName} tidak tersedia." });
            var item = await db.InventoryItems.AsNoTracking().FirstOrDefaultAsync(i =>
                i.Id == line.ItemId.Value && i.WarehouseId == request.WarehouseId);
            if (item is null)
                return Conflict(new { detail = $"Item persediaan untuk {line.ItemName} tidak tersedia." });
            var remaining = line.RequestedQuantity - line.HandedOverQuantity;
            var readyQuantity = Math.Min(remaining, item.Quantity);
            if (readyQuantity <= 0) continue;

            var oldStatus = line.Status;
            line.Status = WorkflowStatuses.ReadyForCollection;
            line.ReadyQuantity = readyQuantity;
            line.AvailableQuantity = item.Quantity;
            line.ShortageQuantity = Math.Max(0, remaining - item.Quantity);
            line.ReadyAt = now;
            line.UpdatedAt = now;
            request.Logs.Add(new StockRequestLog
            {
                UserId = user.Id,
                StockRequestItem = line,
                Action = "ready_for_collection",
                FromStatus = oldStatus,
                ToStatus = line.Status,
                Detail = $"{line.ItemName}: siap diserahkan {readyQuantity} {line.Unit}.",
                CreatedAt = now
            });
            prepared++;
        }
        if (prepared == 0)
            return Conflict(new { detail = "Tidak ada stok yang tersedia untuk diserahkan." });

        var oldRequestStatus = request.Status;
        RefreshSummary(request);
        request.UpdatedAt = now;
        request.ProcessedById = user.Id;
        request.ReadyAt = now;
        request.Logs.Add(new StockRequestLog
        {
            UserId = user.Id,
            Action = "ready_for_collection",
            FromStatus = oldRequestStatus,
            ToStatus = request.Status,
            Detail = $"{prepared} jenis barang siap diserahkan.",
            CreatedAt = now
        });
        await NotifyUserAsync(request.RequesterId, request.WarehouseId,
            "Permintaan siap diambil", $"{request.RequestNumber}: {prepared} jenis barang siap diserahkan.",
            "success", "stock_request", request.Id, $"/stock-requests?spbId={request.Id}");
        await db.SaveChangesAsync();
        return Ok(ToDto(await QueryWithDetails().FirstAsync(r => r.Id == id)));
    }

    [HttpPost("{id:int}/handover")]
    public Task<IActionResult> ConfirmHandover(int id) => ConfirmHandoverCore(id, null);

    [HttpPost("{id:int}/items/{itemId:int}/handover")]
    public Task<IActionResult> ConfirmItemHandover(int id, int itemId) => ConfirmHandoverCore(id, itemId);

    private async Task<IActionResult> ConfirmHandoverCore(int id, int? itemId)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.WarehouseStaff) return Forbid();

        await using var tx = await db.Database.BeginTransactionAsync();
        var request = await QueryWithDetails().FirstOrDefaultAsync(r => r.Id == id && r.RequesterId == user.Id);
        if (request is null) return NotFound();
        var eligible = request.Items.Where(i => (!itemId.HasValue || i.Id == itemId.Value)
            && i.Status == WorkflowStatuses.ReadyForCollection && i.ReadyQuantity > 0).ToList();
        if (eligible.Count == 0)
            return Conflict(new { detail = "Tidak ada barang yang siap diserahkan pada SPB ini." });

        var now = DateTime.UtcNow;
        foreach (var line in eligible)
        {
            if (!line.ItemId.HasValue)
                return Conflict(new { detail = $"Item persediaan untuk {line.ItemName} tidak tersedia." });
            var handoverQuantity = line.ReadyQuantity;
            var claim = await db.StockRequestItems
                .Where(i => i.Id == line.Id && i.Status == WorkflowStatuses.ReadyForCollection)
                .ExecuteUpdateAsync(setters => setters.SetProperty(i => i.Status, WorkflowStatuses.HandingOver));
            if (claim == 0)
                return Conflict(new { detail = "Status barang telah berubah. Muat ulang data lalu coba kembali." });

            var stockChange = await db.InventoryItems
                .Where(i => i.Id == line.ItemId.Value && i.WarehouseId == request.WarehouseId && i.Quantity >= handoverQuantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(i => i.Quantity, i => i.Quantity - handoverQuantity)
                    .SetProperty(i => i.UpdatedAt, now));
            if (stockChange == 0)
                return Conflict(new { detail = $"Stok aktual {line.ItemName} tidak lagi mencukupi." });

            var balance = await db.InventoryItems.Where(i => i.Id == line.ItemId.Value).Select(i => i.Quantity).FirstAsync();
            line.HandedOverQuantity += handoverQuantity;
            line.ReadyQuantity = 0;
            line.AvailableQuantity = balance;
            var remaining = Math.Max(0, line.RequestedQuantity - line.HandedOverQuantity);
            line.ShortageQuantity = Math.Max(0, remaining - balance);
            line.Status = remaining == 0 ? WorkflowStatuses.Completed : WorkflowStatuses.PurchaseRequired;
            line.CompletedAt = remaining == 0 ? now : null;
            line.UpdatedAt = now;
            request.Logs.Add(new StockRequestLog
            {
                UserId = user.Id,
                StockRequestItem = line,
                Action = "stock_handed_over",
                FromStatus = WorkflowStatuses.ReadyForCollection,
                ToStatus = line.Status,
                Detail = $"{line.ItemName}: diserahkan {handoverQuantity}; sisa {remaining}.",
                CreatedAt = now
            });
            db.StockMovements.Add(new StockMovement
            {
                ItemId = line.ItemId.Value,
                MovementType = "out",
                Quantity = handoverQuantity,
                Change = -handoverQuantity,
                BalanceAfter = balance,
                Reference = request.RequestNumber,
                Notes = "Penyerahan stok untuk SPB.",
                CreatedById = user.Id,
                CreatedAt = now
            });
        }

        var oldStatus = request.Status;
        RefreshSummary(request);
        request.UpdatedAt = now;
        request.CompletedAt = request.Status == WorkflowStatuses.Completed ? now : null;
        request.Logs.Add(new StockRequestLog
        {
            UserId = user.Id,
            Action = "stock_handed_over",
            FromStatus = oldStatus,
            ToStatus = request.Status,
            Detail = $"Serah terima {eligible.Count} jenis barang dicatat.",
            CreatedAt = now
        });
        await NotifyWarehouseAdminsAsync(request.WarehouseId,
            "Stok diserahkan", $"{request.RequestNumber}: serah terima {eligible.Count} jenis barang dicatat.",
            "info", "stock_request", request.Id, $"/stock-requests?spbId={request.Id}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(ToDto(await QueryWithDetails().FirstAsync(r => r.Id == id)));
    }

    [HttpPost("{id:int}/purchase-request")]
    public Task<IActionResult> CreatePurchaseRequest(int id, [FromBody] PurchaseRequestCreateRequest body) =>
        CreatePurchaseRequestCore(id, null, body);

    [HttpPost("{id:int}/items/{itemId:int}/purchase-request")]
    public Task<IActionResult> CreateItemPurchaseRequest(int id, int itemId, [FromBody] PurchaseRequestCreateRequest body) =>
        CreatePurchaseRequestCore(id, itemId, body);

    private async Task<IActionResult> CreatePurchaseRequestCore(int id, int? itemId, PurchaseRequestCreateRequest body)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.WarehouseAdmin || !user.WarehouseId.HasValue) return Forbid();
        if (string.IsNullOrWhiteSpace(body.SupplierName) || body.SupplierName.Trim().Length > 160)
            return BadRequest(new { supplier_name = "Nama supplier wajib diisi (maksimal 160 karakter)." });
        if (!System.Net.Mail.MailAddress.TryCreate(body.SupplierEmail, out var mailAddress)
            || !string.Equals(mailAddress.Address, body.SupplierEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { supplier_email = "Alamat email supplier tidak valid." });
        if (body.EstimatedPrice < 0)
            return BadRequest(new { estimated_price = "Estimasi harga tidak boleh negatif." });

        await using var tx = await db.Database.BeginTransactionAsync();
        var request = await QueryWithDetails().FirstOrDefaultAsync(r =>
            r.Id == id && r.WarehouseId == user.WarehouseId.Value);
        if (request is null) return NotFound();
        var line = request.Items.FirstOrDefault(i =>
            (!itemId.HasValue || i.Id == itemId.Value)
            && i.Status is WorkflowStatuses.PartiallyAvailable or WorkflowStatuses.PurchaseRequired);
        if (line is null)
            return Conflict(new { detail = "Tidak ada barang dengan kekurangan stok yang dapat diajukan ke supplier." });
        if (!line.ItemId.HasValue)
            return Conflict(new { detail = $"Item persediaan untuk {line.ItemName} tidak tersedia." });
        var item = await db.InventoryItems.AsNoTracking().FirstOrDefaultAsync(i =>
            i.Id == line.ItemId.Value && i.WarehouseId == request.WarehouseId);
        if (item is null)
            return Conflict(new { detail = $"Item persediaan untuk {line.ItemName} tidak tersedia." });

        var remaining = line.RequestedQuantity - line.HandedOverQuantity;
        var shortage = Math.Max(0, remaining - item.Quantity);
        if (shortage == 0)
            return Conflict(new { detail = "Stok saat ini sudah cukup; periksa ulang stok dan tandai siap diambil." });

        var oldStatus = line.Status;
        var claim = await db.StockRequestItems
            .Where(i => i.Id == line.Id && i.StockRequestId == id
                && (i.Status == WorkflowStatuses.PartiallyAvailable || i.Status == WorkflowStatuses.PurchaseRequired))
            .ExecuteUpdateAsync(setters => setters.SetProperty(i => i.Status, WorkflowStatuses.PendingSuperAdminApproval));
        if (claim == 0)
            return Conflict(new { detail = "Status barang telah berubah. Muat ulang data lalu coba kembali." });

        var now = DateTime.UtcNow;
        line.Status = WorkflowStatuses.PendingSuperAdminApproval;
        line.AvailableQuantity = item.Quantity;
        line.ShortageQuantity = shortage;
        line.UpdatedAt = now;
        RefreshSummary(request);
        request.UpdatedAt = now;
        var purchaseRequest = new PurchaseRequest
        {
            RequestNumber = $"PO-{now:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            RequestType = "spb_based",
            StockRequestId = request.Id,
            StockRequestItemId = line.Id,
            RequestedById = user.Id,
            WarehouseId = request.WarehouseId,
            ItemId = line.ItemId,
            ItemName = line.ItemName,
            ItemSku = line.ItemSku,
            Unit = line.Unit,
            RequestedQuantity = shortage,
            AvailableQuantity = item.Quantity,
            ShortageQuantity = shortage,
            SupplierName = body.SupplierName.Trim(),
            SupplierEmail = mailAddress.Address,
            EstimatedPrice = body.EstimatedPrice,
            Reason = string.IsNullOrWhiteSpace(body.Reason) ? request.Reason : body.Reason.Trim(),
            Notes = body.Notes?.Trim() ?? string.Empty,
            Status = WorkflowStatuses.PendingApproval,
            CreatedAt = now,
            UpdatedAt = now
        };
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
            RequestedQuantity = shortage,
            SupplierName = purchaseRequest.SupplierName,
            SupplierEmail = purchaseRequest.SupplierEmail,
            EstimatedUnitPrice = body.EstimatedPrice
        });
        request.Logs.Add(new StockRequestLog
        {
            UserId = user.Id,
            StockRequestItem = line,
            Action = "purchase_request_created",
            FromStatus = oldStatus,
            ToStatus = line.Status,
            Detail = $"Purchase Request {purchaseRequest.RequestNumber} dibuat untuk {shortage} {line.Unit}.",
            CreatedAt = now
        });
        purchaseRequest.Logs.Add(new PurchaseRequestLog
        {
            UserId = user.Id,
            Action = "created",
            ToStatus = purchaseRequest.Status,
            Detail = $"Dibuat dari SPB {request.RequestNumber}.",
            CreatedAt = now
        });
        db.PurchaseRequests.Add(purchaseRequest);
        await db.SaveChangesAsync();
        await NotifySuperAdminsAsync(request.WarehouseId,
            "Purchase Request menunggu approval",
            $"{purchaseRequest.RequestNumber}: {line.ItemName}, {shortage} {line.Unit}.", "warning",
            "purchase_request", purchaseRequest.Id, $"/approval?purchaseRequestId={purchaseRequest.Id}");
        await NotifyUserAsync(request.RequesterId, request.WarehouseId,
            "Permintaan pembelian diajukan",
            $"{purchaseRequest.RequestNumber} menunggu persetujuan Super Admin.", "info",
            "stock_request", request.Id, $"/stock-requests?spbId={request.Id}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        var result = await db.PurchaseRequests
            .Include(p => p.StockRequest).ThenInclude(s => s!.Requester)
            .Include(p => p.Lines).ThenInclude(line => line.Item)
            .Include(p => p.RequestedBy).Include(p => p.Warehouse).Include(p => p.Approver)
            .Include(p => p.Approvals).ThenInclude(a => a.Approver)
            .Include(p => p.Logs).ThenInclude(l => l.User)
            .Include(p => p.EmailLogs)
            .FirstAsync(p => p.Id == purchaseRequest.Id);
        return StatusCode(StatusCodes.Status201Created, PurchaseRequestsController.ToDto(result));
    }

    private User? _currentUser;

    private async Task<User?> CurrentUserAsync()
    {
        _currentUser ??= await db.Users.FirstOrDefaultAsync(u =>
            u.Id == ControllerHelper.GetUserId(User) && u.IsActive);
        return _currentUser;
    }

    private IQueryable<StockRequest> QueryWithDetails() => db.StockRequests
        .Include(r => r.Requester)
        .Include(r => r.Warehouse)
        .Include(r => r.ProcessedBy)
        .Include(r => r.Items)
        .Include(r => r.Logs).ThenInclude(l => l.User);

    private async Task NotifyWarehouseAdminsAsync(
        int warehouseId,
        string title,
        string message,
        string level,
        string? relatedEntityType = null,
        int? relatedEntityId = null,
        string? targetUrl = null)
    {
        var admins = await db.Users.Where(u => u.IsActive && u.Role == Roles.WarehouseAdmin && u.WarehouseId == warehouseId)
            .Select(u => u.Id).ToListAsync();
        foreach (var adminId in admins)
            await NotifyUserAsync(adminId, warehouseId, title, message, level, relatedEntityType, relatedEntityId, targetUrl);
    }

    private Task NotifySuperAdminsAsync(
        int warehouseId,
        string title,
        string message,
        string level,
        string? relatedEntityType = null,
        int? relatedEntityId = null,
        string? targetUrl = null) =>
        AddNotificationsAsync(db.Users.Where(u => u.IsActive && u.Role == Roles.SuperAdmin).Select(u => u.Id),
            warehouseId, title, message, level, relatedEntityType, relatedEntityId, targetUrl);

    private Task NotifyUserAsync(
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
        return Task.CompletedTask;
    }

    private async Task AddNotificationsAsync(
        IQueryable<int> userIds,
        int warehouseId,
        string title,
        string message,
        string level,
        string? relatedEntityType = null,
        int? relatedEntityId = null,
        string? targetUrl = null)
    {
        var ids = await userIds.ToListAsync();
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

    private static void AddPdfMetaCell(TableDescriptor table, string label, string value)
    {
        table.Cell().BorderBottom(0.5f).BorderColor("#D9DCE1").Padding(5).Text(label).FontColor(Colors.Grey.Darken2);
        table.Cell().BorderBottom(0.5f).BorderColor("#D9DCE1").Padding(5).Text(value);
    }

    private static void PdfCell(TableDescriptor table, string value) =>
        table.Cell().Border(0.5f).BorderColor("#D9DCE1").Padding(5).Text(value);

    private static void AddSignatureCell(RowDescriptor row, string role, string name)
    {
        row.RelativeItem().Border(0.5f).BorderColor("#D9DCE1").Padding(10).Column(column =>
        {
            column.Item().Text(role).Bold();
            column.Item().PaddingTop(42).BorderBottom(0.5f).BorderColor(Colors.Grey.Medium);
            column.Item().PaddingTop(4).Text(name);
        });
    }

    internal static void RefreshSummary(StockRequest request)
    {
        var lines = request.Items;
        if (lines.Count == 0) return;
        var first = lines[0];
        request.ItemId = first.ItemId;
        request.ItemName = first.ItemName;
        request.ItemSku = first.ItemSku;
        request.Unit = first.Unit;
        request.RequestedQuantity = lines.Sum(i => i.RequestedQuantity);
        request.HandedOverQuantity = lines.Sum(i => i.HandedOverQuantity);
        request.ReadyQuantity = lines.Sum(i => i.ReadyQuantity);
        request.AvailableQuantity = lines.Any(i => i.AvailableQuantity.HasValue)
            ? lines.Sum(i => i.AvailableQuantity ?? 0)
            : null;
        request.ShortageQuantity = lines.Any(i => i.ShortageQuantity.HasValue)
            ? lines.Sum(i => i.ShortageQuantity ?? 0)
            : null;

        var statuses = lines.Select(i => i.Status).ToHashSet(StringComparer.Ordinal);
        request.Status = statuses.All(s => s == WorkflowStatuses.Completed)
            ? WorkflowStatuses.Completed
            : statuses.Contains(WorkflowStatuses.ReadyForCollection)
                ? WorkflowStatuses.ReadyForCollection
                : statuses.Contains(WorkflowStatuses.PendingSuperAdminApproval)
                    ? WorkflowStatuses.PendingSuperAdminApproval
                    : statuses.Contains(WorkflowStatuses.SupplierEmailFailed)
                        ? WorkflowStatuses.SupplierEmailFailed
                        : statuses.Contains(WorkflowStatuses.WaitingForDelivery)
                            ? WorkflowStatuses.WaitingForDelivery
                            : statuses.Contains(WorkflowStatuses.StockReceived)
                                ? WorkflowStatuses.StockReceived
                                : statuses.Contains(WorkflowStatuses.CheckingStock)
                                    ? WorkflowStatuses.CheckingStock
                                    : statuses.Contains(WorkflowStatuses.PartiallyAvailable)
                                        ? WorkflowStatuses.PartiallyAvailable
                                        : statuses.Contains(WorkflowStatuses.PurchaseRequired)
                                            ? WorkflowStatuses.PurchaseRequired
                                            : WorkflowStatuses.PendingWarehouseAdmin;
        request.CompletedAt = request.Status == WorkflowStatuses.Completed
            ? lines.Max(i => i.CompletedAt)
            : null;
    }

    private static StockRequestDto ToDto(StockRequest request) => new()
    {
        Id = request.Id,
        RequestNumber = request.RequestNumber,
        Requester = request.RequesterId,
        RequesterName = request.Requester.DisplayName,
        Warehouse = request.WarehouseId,
        WarehouseName = request.Warehouse.Name,
        DepartmentOrLocation = request.DepartmentOrLocation,
        Item = request.ItemId,
        ItemName = request.ItemName,
        ItemSku = request.ItemSku,
        Unit = request.Unit,
        RequestedQuantity = request.RequestedQuantity,
        HandedOverQuantity = request.HandedOverQuantity,
        ReadyQuantity = request.ReadyQuantity,
        AvailableQuantity = request.AvailableQuantity,
        ShortageQuantity = request.ShortageQuantity,
        Reason = request.Reason,
        Notes = request.Notes,
        Status = request.Status,
        ProcessedBy = request.ProcessedById,
        ProcessedByName = request.ProcessedBy?.DisplayName,
        CreatedAt = request.CreatedAt,
        UpdatedAt = request.UpdatedAt,
        CheckedAt = request.CheckedAt,
        ReadyAt = request.ReadyAt,
        CompletedAt = request.CompletedAt,
        Items = request.Items.OrderBy(i => i.Id).Select(i => new StockRequestItemDto
        {
            Id = i.Id,
            Item = i.ItemId,
            ItemName = i.ItemName,
            ItemSku = i.ItemSku,
            Unit = i.Unit,
            RequestedQuantity = i.RequestedQuantity,
            HandedOverQuantity = i.HandedOverQuantity,
            ReadyQuantity = i.ReadyQuantity,
            AvailableQuantity = i.AvailableQuantity,
            ShortageQuantity = i.ShortageQuantity,
            Status = i.Status,
            CheckedAt = i.CheckedAt,
            ReadyAt = i.ReadyAt,
            CompletedAt = i.CompletedAt
        }).ToList(),
        Logs = request.Logs.OrderBy(l => l.CreatedAt).Select(l => new StockRequestLogDto
        {
            Id = l.Id,
            Action = l.Action,
            FromStatus = l.FromStatus,
            ToStatus = l.ToStatus,
            Detail = l.Detail,
            UserName = l.User?.DisplayName,
            CreatedAt = l.CreatedAt
        }).ToList()
    };
}
