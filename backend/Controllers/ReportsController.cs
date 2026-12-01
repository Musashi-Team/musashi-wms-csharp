using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;
using MusashiWms.Api.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/reports")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class ReportsController : ControllerBase
{
    private readonly WmsDbContext _db;
    private readonly WmsBusinessService _biz;

    public ReportsController(WmsDbContext db, WmsBusinessService biz)
    {
        _db = db;
        _biz = biz;
    }

    private static string FmtDt(DateTime? dt) =>
        dt.HasValue ? TimeHelper.ToLocal(dt.Value).ToString("yyyy-MM-dd HH:mm") : string.Empty;

    [HttpGet("{slug}")]
    public async Task<IActionResult> GetReport(
        string slug,
        [FromQuery] int? warehouse,
        [FromQuery(Name = "date_from")] string? dateFromRaw,
        [FromQuery(Name = "date_to")] string? dateToRaw,
        [FromQuery] string? export)
    {
        DateOnly? dateFrom = DateOnly.TryParse(dateFromRaw, out var df) ? df : null;
        DateOnly? dateTo = DateOnly.TryParse(dateToRaw, out var dt) ? dt : null;

        (string Title, string[] Headers, List<object?[]> Rows)? result = slug switch
        {
            "assets" => await BuildAssetReportAsync(warehouse),
            "maintenance" => await BuildMaintenanceReportAsync(warehouse, dateFrom, dateTo),
            "work-orders" => await BuildWorkOrderReportAsync(warehouse, dateFrom, dateTo),
            "inventory" => await BuildInventoryReportAsync(warehouse),
            "stock-movements" => await BuildStockMovementReportAsync(warehouse, dateFrom, dateTo),
            "asset-downtime" => await BuildAssetDowntimeReportAsync(warehouse, dateFrom, dateTo),
            _ => null
        };

        if (result is null)
            return NotFound(new { detail = "Jenis laporan tidak ditemukan." });

        var (title, headers, rows) = result.Value;

        if (string.IsNullOrWhiteSpace(export))
        {
            var preview = rows.Take(200)
                .Select(r => r.Select(v => v?.ToString() ?? string.Empty).ToArray())
                .ToList();
            return Ok(new { title, headers, rows = preview, total = rows.Count });
        }

        var filename = $"{slug}-{TimeHelper.LocalDate():yyyy-MM-dd}";
        if (export == "xlsx")
        {
            var bytes = ToXlsx(title, headers, rows);
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{filename}.xlsx");
        }
        if (export == "pdf")
        {
            var bytes = ToPdf(title, headers, rows);
            return File(bytes, "application/pdf", $"{filename}.pdf");
        }

        return BadRequest(new { export = "Gunakan xlsx atau pdf." });
    }

    private async Task<(string, string[], List<object?[]>)> BuildAssetReportAsync(int? warehouse)
    {
        var q = _db.Assets.Include(a => a.Category).Include(a => a.Warehouse).ThenInclude(w => w.Plant).AsQueryable();
        if (warehouse.HasValue) q = q.Where(a => a.WarehouseId == warehouse.Value);
        var list = await q.OrderBy(a => a.AssetId).ToListAsync();
        var headers = new[] { "Asset ID", "Name", "Category", "Serial Number", "Plant", "Purchase Date", "Condition", "Status" };
        var rows = list.Select(a => new object?[]
        {
            a.AssetId, a.Name, a.Category?.Name ?? "", a.SerialNumber, a.Warehouse.Plant?.Name ?? "",
            a.PurchaseDate?.ToString("yyyy-MM-dd") ?? "", Asset.GetConditionDisplay(a.Condition), Asset.GetStatusDisplay(a.Status)
        }).ToList();
        return ("Asset Report", headers, rows);
    }

    private async Task<(string, string[], List<object?[]>)> BuildMaintenanceReportAsync(int? warehouse, DateOnly? df, DateOnly? dt)
    {
        var q = _db.MaintenanceHistories.Include(h => h.Asset).Include(h => h.PerformedBy).Include(h => h.WorkOrder).AsQueryable();
        if (warehouse.HasValue) q = q.Where(h => h.Asset.WarehouseId == warehouse.Value);
        if (df.HasValue) q = q.Where(h => h.PerformedAt >= df.Value);
        if (dt.HasValue) q = q.Where(h => h.PerformedAt <= dt.Value);
        var list = await q.OrderByDescending(h => h.PerformedAt).ThenByDescending(h => h.Id).ToListAsync();
        var headers = new[] { "Date", "Asset ID", "Asset", "Type", "Work Order", "Performed By", "Notes" };
        var rows = list.Select(h => new object?[]
        {
            h.PerformedAt.ToString("yyyy-MM-dd"), h.Asset.AssetId, h.Asset.Name,
            char.ToUpper(h.MaintenanceType[0]) + h.MaintenanceType[1..],
            h.WorkOrder?.WoNumber ?? "", h.PerformedBy?.DisplayName ?? "", h.Notes
        }).ToList();
        return ("Maintenance Report", headers, rows);
    }

    private async Task<(string, string[], List<object?[]>)> BuildWorkOrderReportAsync(int? warehouse, DateOnly? df, DateOnly? dt)
    {
        await _biz.RefreshOverdueAsync();
        var q = _db.WorkOrders.Include(w => w.Asset).Include(w => w.Warehouse).ThenInclude(warehouse => warehouse.Plant).Include(w => w.AssignedTo).AsQueryable();
        if (warehouse.HasValue) q = q.Where(w => w.WarehouseId == warehouse.Value);
        if (df.HasValue) q = q.Where(w => w.DueDate >= df.Value);
        if (dt.HasValue) q = q.Where(w => w.DueDate <= dt.Value);
        var list = await q.OrderBy(w => w.DueDate).ThenByDescending(w => w.Id).ToListAsync();
        var headers = new[] { "WO ID", "Title", "Asset", "Plant", "Type", "Priority", "Status", "Due Date", "Assigned To", "Completed At" };
        var rows = list.Select(w => new object?[]
        {
            w.WoNumber, w.Title, w.Asset?.Name ?? "", w.Warehouse.Plant?.Name ?? "",
            WorkOrder.GetWoTypeDisplay(w.WoType), WorkOrder.GetPriorityDisplay(w.Priority),
            WorkOrder.GetStatusDisplay(w.Status), w.DueDate.ToString("yyyy-MM-dd"),
            w.AssignedTo?.DisplayName ?? "", FmtDt(w.CompletedAt)
        }).ToList();
        return ("Request PO Report", headers, rows);
    }

    private async Task<(string, string[], List<object?[]>)> BuildInventoryReportAsync(int? warehouse)
    {
        var q = _db.InventoryItems.AsQueryable();
        if (warehouse.HasValue) q = q.Where(i => i.WarehouseId == warehouse.Value);
        var list = await q.OrderBy(i => i.Name).ToListAsync();
        static string Label(string s) => s switch
        {
            "ok" => "OK",
            "reorder" => "Re-order",
            "critical" => "Critical",
            "out" => "Out of stock",
            "over" => "Overstock",
            _ => s
        };
        var headers = new[] { "SKU", "Name", "Category", "Unit", "Qty", "Min", "Max", "Re-Order Level", "Re-Order Qty", "Status" };
        var rows = list.Select(i => new object?[]
        {
            i.Sku, i.Name, i.Category, i.Unit, i.Quantity, i.MinStock, i.MaxStock,
            i.ReorderLevel, i.ReorderQuantity, Label(i.StockStatus)
        }).ToList();
        return ("Inventory Report", headers, rows);
    }

    private async Task<(string, string[], List<object?[]>)> BuildStockMovementReportAsync(int? warehouse, DateOnly? df, DateOnly? dt)
    {
        var q = _db.StockMovements.Include(m => m.Item).Include(m => m.CreatedBy).AsQueryable();
        if (warehouse.HasValue) q = q.Where(m => m.Item.WarehouseId == warehouse.Value);
        var list = await q.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).ToListAsync();
        if (df.HasValue) list = list.Where(m => DateOnly.FromDateTime(TimeHelper.ToLocal(m.CreatedAt)) >= df.Value).ToList();
        if (dt.HasValue) list = list.Where(m => DateOnly.FromDateTime(TimeHelper.ToLocal(m.CreatedAt)) <= dt.Value).ToList();

        var headers = new[] { "Date", "SKU", "Item", "Type", "Qty", "Change", "Balance", "Reference", "By" };
        var rows = list.Select(m => new object?[]
        {
            FmtDt(m.CreatedAt), m.Item.Sku, m.Item.Name, StockMovement.GetMovementDisplay(m.MovementType),
            m.Quantity, m.Change, m.BalanceAfter, m.Reference, m.CreatedBy?.DisplayName ?? ""
        }).ToList();
        return ("Stock Movement Report", headers, rows);
    }

    private async Task<(string, string[], List<object?[]>)> BuildAssetDowntimeReportAsync(int? warehouse, DateOnly? df, DateOnly? dt)
    {
        var now = DateTime.UtcNow;
        var q = _db.WorkOrders.Include(w => w.Asset)
            .Where(w => w.WoType == "corrective" && w.AssetId != null && w.Status != "cancelled");
        if (warehouse.HasValue) q = q.Where(w => w.WarehouseId == warehouse.Value);

        var list = await q.ToListAsync();
        if (df.HasValue) list = list.Where(w => DateOnly.FromDateTime(TimeHelper.ToLocal(w.CreatedAt)) >= df.Value).ToList();
        if (dt.HasValue) list = list.Where(w => DateOnly.FromDateTime(TimeHelper.ToLocal(w.CreatedAt)) <= dt.Value).ToList();

        var grouped = list.GroupBy(w => w.AssetId!.Value).Select(g =>
        {
            var asset = g.First().Asset!;
            double hours = g.Sum(wo => Math.Max(((wo.CompletedAt ?? now) - wo.CreatedAt).TotalHours, 0));
            return (Asset: asset, Count: g.Count(), Hours: Math.Round(hours, 1));
        }).OrderByDescending(x => x.Hours).ToList();

        var headers = new[] { "Asset ID", "Asset", "Current Status", "Corrective WOs", "Downtime (hours)" };
        var rows = grouped.Select(d => new object?[]
        {
            d.Asset.AssetId, d.Asset.Name, Asset.GetStatusDisplay(d.Asset.Status), d.Count, d.Hours
        }).ToList();
        return ("Asset Downtime Report", headers, rows);
    }

    private static byte[] ToXlsx(string title, string[] headers, List<object?[]> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(title.Length > 30 ? title[..30] : title);

        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EF2935");
        }

        for (int r = 0; r < rows.Count; r++)
        {
            for (int c = 0; c < headers.Length; c++)
            {
                var val = rows[r][c];
                var cell = ws.Cell(r + 2, c + 1);
                if (val is int i) cell.Value = i;
                else if (val is double d) cell.Value = d;
                else cell.Value = val?.ToString() ?? string.Empty;
            }
        }

        ws.Columns().AdjustToContents(10, 50);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static byte[] ToPdf(string title, string[] headers, List<object?[]> rows)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var stamp = TimeHelper.LocalNow().ToString("yyyy-MM-dd HH:mm");

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(7));

                page.Header().Column(col =>
                {
                    col.Item().Text($"MUSASHI - {title}").FontSize(14).Bold();
                    col.Item().Text($"Generated {stamp} - {rows.Count} rows").FontSize(9).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingBottom(8);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        for (int i = 0; i < headers.Length; i++)
                            cols.RelativeColumn();
                    });

                    table.Header(header =>
                    {
                        foreach (var h in headers)
                        {
                            header.Cell().Background("#FDECED").Border(0.5f).BorderColor("#D9DCE1").Padding(4)
                                .Text(h).Bold();
                        }
                    });

                    foreach (var row in rows)
                    {
                        foreach (var val in row)
                        {
                            table.Cell().Border(0.5f).BorderColor("#D9DCE1").Padding(4)
                                .Text(val?.ToString() ?? string.Empty);
                        }
                    }
                });
            });
        });

        return doc.GeneratePdf();
    }
}
