using System.Globalization;
using System.Security.Cryptography;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using MusashiWms.Api.Common;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Services;

public class PurchaseOrderDocumentService(IConfiguration configuration, IHostEnvironment environment)
{
    public byte[] Generate(PurchaseRequest request)
    {
        if (request.ApproverId is null || request.ApprovedAt is null
            || request.ApprovalStatus != WorkflowStatuses.Approved
            || string.IsNullOrWhiteSpace(request.VerificationToken))
            throw new InvalidOperationException("Purchase Order harus disetujui sebelum dokumen dapat dibuat.");

        QuestPDF.Settings.License = LicenseType.Community;
        var verifyUrl = BuildVerificationUrl(request.VerificationToken);
        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(verifyUrl, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(qrData);
        var qrImage = qrCode.GetGraphic(5);
        using var logoStream = typeof(PurchaseOrderDocumentService).Assembly
            .GetManifestResourceStream("MusashiWms.Api.Assets.musashi_logo_h.png");
        if (logoStream is null) throw new InvalidOperationException("Logo MUSASHI untuk Purchase Order tidak ditemukan.");
        using var logoMemory = new MemoryStream();
        logoStream.CopyTo(logoMemory);
        var logo = logoMemory.ToArray();

        var companyName = configuration["PurchaseOrder:CompanyName"] ?? " ";
        var companyAddress = configuration["PurchaseOrder:CompanyAddress"] ?? string.Empty;
        var companyEmail = configuration["PurchaseOrder:CompanyEmail"] ?? string.Empty;
        var companyPhone = configuration["PurchaseOrder:CompanyPhone"] ?? string.Empty;
        if (request.Lines.Count == 0)
            throw new InvalidOperationException("Purchase Request harus memiliki minimal satu rincian barang.");
        var orderLines = request.Lines.OrderBy(line => line.Id).ToList();
        var subtotal = orderLines.All(line => line.EstimatedUnitPrice.HasValue)
            ? orderLines.Sum(line => line.EstimatedUnitPrice!.Value * line.RequestedQuantity)
            : (decimal?)null;

        var document = Document.Create(documentBuilder =>
        {
            documentBuilder.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(34);
                page.DefaultTextStyle(style => style.FontSize(9));
                page.Header().Row(row =>
                {
                    row.ConstantItem(120).Height(42).Image(logo).FitArea();
                    row.RelativeItem().Column(column =>
                    {
                        column.Item().AlignRight().Text("PURCHASE ORDER").FontSize(14).Bold().FontColor("#8B1E2D");
                        column.Item().AlignRight().Text(request.RequestNumber).FontSize(10);
                    });
                });
                page.Content().PaddingTop(16).Column(column =>
                {
                    column.Spacing(10);
                    if (!string.IsNullOrWhiteSpace(companyAddress))
                        column.Item().Text(companyAddress).FontColor(Colors.Grey.Darken2);
                    var companyContact = string.Join(" · ", new[] { companyEmail, companyPhone }.Where(value => !string.IsNullOrWhiteSpace(value)));
                    if (!string.IsNullOrWhiteSpace(companyContact))
                        column.Item().Text(companyContact).FontColor(Colors.Grey.Darken2);

                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });
                        AddInfoCell(table, "Issued Date", FormatDate(request.ApprovedAt.Value));
                        AddInfoCell(table, "Document Status", "APPROVED");
                        AddInfoCell(table, "Supplier", request.SupplierName);
                        AddInfoCell(table, "Supplier Email", request.SupplierEmail);
                        AddInfoCell(table, "PO Number", request.RequestNumber);
                        AddInfoCell(table, "Order Date", FormatDate(request.CreatedAt));
                        AddInfoCell(table, "Reference SPB", request.StockRequest?.RequestNumber ?? "Stock Reorder");
                        var plantAddress = request.Warehouse.Plant?.Address;
                        var deliveryLocation = string.IsNullOrWhiteSpace(plantAddress)
                            ? request.Warehouse.Name
                            : $"{request.Warehouse.Name}\n{plantAddress}";
                        AddInfoCell(table, "Warehouse / Delivery Location", deliveryLocation);
                        AddInfoCell(table, "Requested By", request.RequestedBy.DisplayName);
                        AddInfoCell(table, "Approved By", request.ApprovedByName);
                    });

                    column.Item().Text("Order Details").FontSize(11).Bold();
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(28);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(0.9f);
                            columns.RelativeColumn(0.8f);
                            columns.RelativeColumn(1.2f);
                            columns.RelativeColumn(1.2f);
                        });
                        table.Header(header =>
                        {
                            foreach (var title in new[] { "No", "Item Name", "SKU", "Description", "Qty", "Unit", "Unit Price", "Subtotal" })
                                header.Cell().Background("#FDECED").Border(0.5f).BorderColor("#D9DCE1").Padding(5).Text(title).Bold();
                        });

                        for (var index = 0; index < orderLines.Count; index++)
                        {
                            var line = orderLines[index];
                            var lineSubtotal = line.EstimatedUnitPrice.HasValue
                                ? line.EstimatedUnitPrice.Value * line.RequestedQuantity
                                : (decimal?)null;
                            AddOrderCell(table, (index + 1).ToString(CultureInfo.InvariantCulture));
                            AddOrderCell(table, line.ItemName);
                            AddOrderCell(table, line.ItemSku);
                            AddOrderCell(table, line.Item?.Description ?? string.Empty);
                            AddOrderCell(table, line.RequestedQuantity.ToString(CultureInfo.InvariantCulture));
                            AddOrderCell(table, line.Unit);
                            AddOrderCell(table, FormatAmount(line.EstimatedUnitPrice));
                            AddOrderCell(table, FormatAmount(lineSubtotal));
                        }
                    });

                    column.Item().AlignRight().Width(250).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });
                        AddSummaryCell(table, "Subtotal", FormatAmount(subtotal));
                        AddSummaryCell(table, "Grand Total", FormatAmount(subtotal), true);
                    });

                    column.Item().Text("Terms and Conditions").FontSize(10).Bold();
                    column.Item().Column(terms =>
                    {
                        terms.Spacing(3);
                        terms.Item().Text("• Supplier must confirm receipt of this Purchase Order.");
                        terms.Item().Text("• Supplier must provide the estimated delivery date.");
                        terms.Item().Text("• Delivered goods must match the specifications and quantities stated in this order.");
                        terms.Item().Text("• Additional information may be coordinated through the company contact listed above.");
                    });

                    column.Item().PaddingTop(18).AlignRight().Width(440).ShowEntire().Row(signatures =>
                    {
                        signatures.RelativeItem().Border(1).BorderColor("#89919C").Padding(10).Column(signature =>
                        {
                            signature.Spacing(4);
                            signature.Item().Text("Approved By").Bold();
                            signature.Item().Text("Super Admin");
                            signature.Item().AlignCenter().Width(88).Height(88).Image(qrImage).FitArea();
                            signature.Item().Text(request.ApprovedByName).Bold();
                            signature.Item().Text(FormatDate(request.ApprovedAt.Value));
                        });
                        signatures.ConstantItem(12);
                        signatures.RelativeItem().Border(1).BorderColor("#89919C").Padding(10).Column(signature =>
                        {
                            signature.Spacing(4);
                            signature.Item().Text("Supplier Confirmation").Bold();
                            signature.Item().Text("Supplier Representative");
                            signature.Item().AlignCenter().Width(88).Height(88).Border(1).BorderColor("#D9DCE1");
                            signature.Item().Text(request.SupplierName).Bold();
                            signature.Item().Text("Confirmation Date: __________________");
                        });
                    });
                });
                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span($"{companyName}  ·  ");
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        });
        return document.GeneratePdf();
    }

    public static string CalculateSha256(byte[] document) =>
        Convert.ToHexString(SHA256.HashData(document)).ToLowerInvariant();

    private string BuildVerificationUrl(string token)
    {
        var baseUrl = configuration["PurchaseOrder:VerificationBaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()?.FirstOrDefault();
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Fragment)
            || (environment.IsProduction() && (uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback)))
            throw new InvalidOperationException("Atur PurchaseOrder:VerificationBaseUrl ke URL publik aplikasi sebelum approval PO.");
        return new Uri(uri, $"verify-purchase-order/{Uri.EscapeDataString(token)}").ToString();
    }

    private static string FormatDate(DateTime value) =>
        TimeHelper.ToLocal(value).ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture);

    private static string FormatAmount(decimal? value) =>
        value?.ToString("N2", CultureInfo.InvariantCulture) ?? "Not provided";

    private static void AddInfoCell(TableDescriptor table, string label, string value)
    {
        table.Cell().Background("#F7F8FA").Border(0.5f).BorderColor("#D9DCE1").Padding(6).Text(label).Bold();
        table.Cell().Border(0.5f).BorderColor("#D9DCE1").Padding(6).Text(value);
    }

    private static void AddOrderCell(TableDescriptor table, string value) =>
        table.Cell().Border(0.5f).BorderColor("#D9DCE1").Padding(5).Text(value);

    private static void AddSummaryCell(TableDescriptor table, string label, string value, bool emphasize = false)
    {
        var labelCell = table.Cell().Border(0.5f).BorderColor("#D9DCE1").Padding(6);
        var valueCell = table.Cell().Border(0.5f).BorderColor("#D9DCE1").Padding(6);
        if (emphasize)
        {
            labelCell.Background("#FDECED").Text(label).Bold();
            valueCell.Background("#FDECED").Text(value).Bold();
        }
        else
        {
            labelCell.Text(label);
            valueCell.Text(value);
        }
    }
}
