using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;
using MusashiWms.Api.Services;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/purchase-orders")]
public class PurchaseOrdersController(WmsDbContext db) : ControllerBase
{
    [HttpGet("verify/{token}")]
    public async Task<IActionResult> Verify(string token)
    {
        var request = await db.PurchaseRequests.AsNoTracking()
            .FirstOrDefaultAsync(p => p.VerificationToken == token);
        if (request is null) return NotFound(new { detail = "Dokumen Purchase Order tidak ditemukan." });
        return Ok(BuildVerification(request));
    }

    [HttpPost("verify/{token}/document")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> VerifyDocument(string token, [FromForm] IFormFile? document)
    {
        if (document is null || document.Length == 0)
            return BadRequest(new { document = "Pilih file PDF untuk diverifikasi." });
        if (document.Length > 20 * 1024 * 1024)
            return BadRequest(new { document = "Ukuran PDF maksimal 20 MB." });

        var request = await db.PurchaseRequests.AsNoTracking()
            .FirstOrDefaultAsync(p => p.VerificationToken == token);
        if (request is null) return NotFound(new { detail = "Dokumen Purchase Order tidak ditemukan." });

        await using var stream = new MemoryStream();
        await document.CopyToAsync(stream);
        var suppliedBytes = stream.ToArray();
        if (suppliedBytes.Length < 5 || !suppliedBytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
            return BadRequest(new { document = "File yang dipilih bukan dokumen PDF yang valid." });

        var result = BuildVerification(request);
        var suppliedHash = PurchaseOrderDocumentService.CalculateSha256(suppliedBytes);
        result.SuppliedDocumentStatus = result.DocumentIntegrityVerified
            && FixedHashEquals(request.DocumentSha256, suppliedHash)
                ? "verified"
                : "mismatch";
        return Ok(result);
    }

    [HttpGet("{id:int}/pdf")]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin)]
    public async Task<IActionResult> Download(int id)
    {
        var user = await db.Users.FirstOrDefaultAsync(u =>
            u.Id == ControllerHelper.GetUserId(User) && u.IsActive);
        if (user is null) return Unauthorized();
        if (user.Role == Roles.WarehouseAdmin)
        {
            if (!user.WarehouseId.HasValue) return Forbid();
        }
        else if (user.Role != Roles.SuperAdmin)
            return Forbid();

        var query = db.PurchaseRequests.AsNoTracking().Where(p => p.Id == id);
        if (user.Role == Roles.WarehouseAdmin)
            query = query.Where(p => p.WarehouseId == user.WarehouseId);
        var request = await query.FirstOrDefaultAsync();
        if (request is null) return NotFound();
        if (request.ApprovalStatus != WorkflowStatuses.Approved || request.PurchaseOrderPdf is null)
            return Conflict(new { detail = "Dokumen PO hanya tersedia setelah approval berhasil." });
        return File(request.PurchaseOrderPdf, "application/pdf", $"PO_{request.RequestNumber}.pdf");
    }

    private static PurchaseOrderDocumentVerificationDto BuildVerification(PurchaseRequest request)
    {
        var approved = request.ApprovalStatus == WorkflowStatuses.Approved
            && request.ApproverId.HasValue
            && request.ApprovedAt.HasValue;
        var hashMatches = approved
            && request.PurchaseOrderPdf is { Length: > 0 }
            && !string.IsNullOrWhiteSpace(request.DocumentSha256)
            && FixedHashEquals(
                request.DocumentSha256,
                PurchaseOrderDocumentService.CalculateSha256(request.PurchaseOrderPdf));
        return new PurchaseOrderDocumentVerificationDto
        {
            RequestNumber = request.RequestNumber,
            SupplierName = request.SupplierName,
            ApprovedBy = request.ApprovedByName,
            ApprovalDate = request.ApprovedAt,
            ApprovalStatus = approved ? "APPROVED" : request.ApprovalStatus.ToUpperInvariant(),
            DocumentIntegrityStatus = hashMatches ? "VERIFIED" : "NOT VERIFIED",
            DocumentIntegrityVerified = hashMatches,
            DocumentSha256 = request.DocumentSha256
        };
    }

    private static bool FixedHashEquals(string? expected, string actual)
    {
        if (string.IsNullOrWhiteSpace(expected) || expected.Length != actual.Length) return false;
        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(expected),
                Convert.FromHexString(actual));
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
