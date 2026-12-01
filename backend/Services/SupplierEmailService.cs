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

    public async Task SendPreOrderAsync(WorkOrder preOrder)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Konfigurasi email supplier belum lengkap.");

        using var message = new MailMessage
        {
            From = new MailAddress(From!),
            Subject = $"Permintaan PO {preOrder.PoNumber} - {preOrder.ProductSku}",
            Body = BuildMessage(preOrder),
            BodyEncoding = Encoding.UTF8,
            SubjectEncoding = Encoding.UTF8
        };
        message.To.Add(new MailAddress(preOrder.SupplierEmail));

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

    private static string BuildMessage(WorkOrder preOrder) => $"""
        Permintaan purchase order dari Musashi WMS

        Nomor PO: {preOrder.PoNumber}
        Produk: {preOrder.ProductSku} - {preOrder.ProductName}
        Jumlah: {preOrder.QuantityRequested}
        Tanggal pemesanan: {preOrder.OrderDate:yyyy-MM-dd}
        Status urgensi: {(preOrder.IsUrgent ? "Urgent" : "Normal")}

        Estimasi lead time:
        - Pemesanan ke supplier: 1 hari
        - Pemrosesan supplier: {preOrder.SupplierProcessingDays} hari
        - Pengiriman ke gudang: {preOrder.ShippingDays} hari
        - Inbound: {preOrder.InboundDays} hari
        - Total: {preOrder.LeadTimeDays} hari
        - Estimasi tiba di gudang: {preOrder.ExpectedArrivalDate:yyyy-MM-dd}

        Warehouse: {preOrder.Warehouse?.Name}
        """;
}
