using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Data;

public static class SeedData
{
    public static async Task SeedAsync(WmsDbContext db, IPasswordHasher<User> hasher, bool reset = false)
    {
        if (reset)
        {
            db.SupplierEmailLogs.RemoveRange(db.SupplierEmailLogs);
            db.PurchaseApprovals.RemoveRange(db.PurchaseApprovals);
            db.PurchaseRequestLogs.RemoveRange(db.PurchaseRequestLogs);
            db.PurchaseRequests.RemoveRange(db.PurchaseRequests);
            db.StockRequestLogs.RemoveRange(db.StockRequestLogs);
            db.StockRequests.RemoveRange(db.StockRequests);
            db.WorkOrderLogs.RemoveRange(db.WorkOrderLogs);
            db.WorkOrderAttachments.RemoveRange(db.WorkOrderAttachments);
            db.WorkOrders.RemoveRange(db.WorkOrders);
            db.MaintenanceHistories.RemoveRange(db.MaintenanceHistories);
            db.MaintenancePlans.RemoveRange(db.MaintenancePlans);
            db.StockMovements.RemoveRange(db.StockMovements);
            db.InventoryItems.RemoveRange(db.InventoryItems);
            db.Assets.RemoveRange(db.Assets);
            db.AssetCategories.RemoveRange(db.AssetCategories);
            db.Notifications.RemoveRange(db.Notifications);
            db.RefreshTokens.RemoveRange(db.RefreshTokens);
            db.Users.RemoveRange(db.Users);
            db.Warehouses.RemoveRange(db.Warehouses);
            db.Plants.RemoveRange(db.Plants);
            await db.SaveChangesAsync();
        }
        else if (await db.Users.AnyAsync())
        {
            return;
        }

        // Buat akun Super Admin dan warehouse default agar aplikasi dapat digunakan saat data external kosong.
        var admin = new User
        {
            Username = "admin",
            FirstName = "Super",
            LastName = "Admin",
            Email = "admin@musashi.local",
            Role = Roles.SuperAdmin,
            IsSuperuser = true,
            IsStaff = true,
            IsActive = true,
            DateJoined = DateTime.UtcNow
        };
        admin.PasswordHash = hasher.HashPassword(admin, "Admin123!");
        db.Users.Add(admin);

        var cikarang = new Plant { Name = "Cikarang", Code = "6410" };
        var karawang = new Plant { Name = "Karawang", Code = "6420" };
        db.Plants.AddRange(cikarang, karawang);
        await db.SaveChangesAsync();

        var warehouse = new Warehouse
        {
            Name = "Main Warehouse",
            Code = "WH-MAIN",
            PlantId = cikarang.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();
    }
}
