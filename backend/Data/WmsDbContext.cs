using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Data;

public class WmsDbContext : DbContext
{
    public WmsDbContext(DbContextOptions<WmsDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<WarehouseZone> WarehouseZones => Set<WarehouseZone>();
    public DbSet<AssetCategory> AssetCategories => Set<AssetCategory>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<MaintenancePlan> MaintenancePlans => Set<MaintenancePlan>();
    public DbSet<MaintenanceHistory> MaintenanceHistories => Set<MaintenanceHistory>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderAttachment> WorkOrderAttachments => Set<WorkOrderAttachment>();
    public DbSet<WorkOrderLog> WorkOrderLogs => Set<WorkOrderLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Username).IsUnique();
            e.HasOne(u => u.Warehouse).WithMany(w => w.Users).HasForeignKey(u => u.WarehouseId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(n => n.Warehouse).WithMany().HasForeignKey(n => n.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(t => t.Token).IsUnique();
            e.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Warehouse>(e =>
        {
            e.HasIndex(w => w.Code).IsUnique();
        });

        modelBuilder.Entity<WarehouseZone>(e =>
        {
            e.HasIndex(z => new { z.WarehouseId, z.Code }).IsUnique();
            e.HasOne(z => z.Warehouse).WithMany(w => w.Zones).HasForeignKey(z => z.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AssetCategory>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
        });

        modelBuilder.Entity<Asset>(e =>
        {
            e.HasIndex(a => a.AssetId).IsUnique();
            e.HasOne(a => a.Category).WithMany(c => c.Assets).HasForeignKey(a => a.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.Warehouse).WithMany(w => w.Assets).HasForeignKey(a => a.WarehouseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Zone).WithMany(z => z.Assets).HasForeignKey(a => a.ZoneId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<InventoryItem>(e =>
        {
            e.HasIndex(i => i.Sku).IsUnique();
            e.HasOne(i => i.Warehouse).WithMany(w => w.InventoryItems).HasForeignKey(i => i.WarehouseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Zone).WithMany(z => z.InventoryItems).HasForeignKey(i => i.ZoneId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<StockMovement>(e =>
        {
            e.HasOne(m => m.Item).WithMany(i => i.Movements).HasForeignKey(m => m.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.CreatedBy).WithMany().HasForeignKey(m => m.CreatedById).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<MaintenancePlan>(e =>
        {
            e.HasOne(p => p.Asset).WithMany(a => a.MaintenancePlans).HasForeignKey(p => p.AssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.Warehouse).WithMany(w => w.MaintenancePlans).HasForeignKey(p => p.WarehouseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.AssignedTo).WithMany().HasForeignKey(p => p.AssignedToId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<MaintenanceHistory>(e =>
        {
            e.HasOne(h => h.Asset).WithMany(a => a.MaintenanceHistories).HasForeignKey(h => h.AssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(h => h.Plan).WithMany(p => p.Histories).HasForeignKey(h => h.PlanId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(h => h.WorkOrder).WithMany(w => w.MaintenanceHistories).HasForeignKey(h => h.WorkOrderId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(h => h.PerformedBy).WithMany().HasForeignKey(h => h.PerformedById).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<WorkOrder>(e =>
        {
            e.HasIndex(w => w.WoNumber).IsUnique();
            e.HasOne(w => w.Asset).WithMany(a => a.WorkOrders).HasForeignKey(w => w.AssetId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(w => w.InventoryItem).WithMany().HasForeignKey(w => w.InventoryItemId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(w => w.Warehouse).WithMany(wh => wh.WorkOrders).HasForeignKey(w => w.WarehouseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(w => w.Zone).WithMany().HasForeignKey(w => w.ZoneId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(w => w.AssignedTo).WithMany().HasForeignKey(w => w.AssignedToId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(w => w.CreatedBy).WithMany().HasForeignKey(w => w.CreatedById).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<WorkOrderAttachment>(e =>
        {
            e.HasOne(a => a.WorkOrder).WithMany(w => w.Attachments).HasForeignKey(a => a.WorkOrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.UploadedBy).WithMany().HasForeignKey(a => a.UploadedById).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<WorkOrderLog>(e =>
        {
            e.HasOne(l => l.WorkOrder).WithMany(w => w.Logs).HasForeignKey(l => l.WorkOrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
