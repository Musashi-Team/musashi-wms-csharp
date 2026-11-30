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
            db.WarehouseZones.RemoveRange(db.WarehouseZones);
            db.Warehouses.RemoveRange(db.Warehouses);
            db.Users.RemoveRange(db.Users);
            await db.SaveChangesAsync();
        }
        else if (await db.Users.AnyAsync())
        {
            return;
        }

        // Hanya buat 1 akun Super Admin awal (tanpa data dummy)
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
        await db.SaveChangesAsync();
    }
}
