using System.Net;
using System.Net.Mail;
using System.Text;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Services;

public class SupplierEmailService(IConfiguration configuration)
{
    private string? Host => configuration["SupplierEmail:Smtp:Host"];
    private string? From => configuration["SupplierEmail:Smtp:From"];
    private string? Username => configuration["SupplierEmail:Smtp:Username"];
    private string? Password => configuration["SupplierEmail:Smtp:Password"];
    private int Port => configuration.GetValue<int?>("SupplierEmail:Smtp:Port") ?? 587;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host)
        && !string.IsNullOrWhiteSpace(From)
        && Port is > 0 and <= 65535
        && (string.IsNullOrWhiteSpace(Username) == string.IsNullOrWhiteSpace(Password));

    public async Task SendPurchaseOrderAsync(WorkOrder workOrder)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Konfigurasi email supplier belum lengkap.");

        using var message = new MailMessage
        {
            From = new MailAddress(From!),
            Subject = $"Permintaan PO {workOrder.WoNumber} - {workOrder.ProductSku}",
            Body = BuildMessage(workOrder),
            BodyEncoding = Encoding.UTF8,
            SubjectEncoding = Encoding.UTF8
        };
        message.To.Add(new MailAddress(workOrder.SupplierEmail));

        using var client = new SmtpClient(Host!, Port)
        {
            EnableSsl = configuration.GetValue<bool?>("SupplierEmail:Smtp:EnableSsl") ?? true,
            UseDefaultCredentials = false,
            Timeout = 15000
        };

        if (!string.IsNullOrWhiteSpace(Username))
            client.Credentials = new NetworkCredential(Username, Password);

        await client.SendMailAsync(message);
    }

    private static string BuildMessage(WorkOrder workOrder) => $"""
        Permintaan purchase order dari Musashi WMS

        Nomor PO: {workOrder.WoNumber}
        Produk: {workOrder.ProductSku} - {workOrder.ProductName}
        Jumlah: {workOrder.QuantityRequested}
        Tanggal pemesanan: {workOrder.OrderDate:yyyy-MM-dd}
        Status urgensi: {(workOrder.IsUrgent ? "Urgent" : "Normal")}

        Estimasi lead time:
        - Pemesanan ke supplier: 1 hari
        - Pemrosesan supplier: {workOrder.SupplierProcessingDays} hari
        - Pengiriman ke gudang: {workOrder.ShippingDays} hari
        - Inbound: {workOrder.InboundDays} hari
        - Total: {workOrder.LeadTimeDays} hari
        - Estimasi tiba di gudang: {workOrder.ExpectedArrivalDate:yyyy-MM-dd}

        Warehouse: {workOrder.Warehouse?.Name}
        """;
}
