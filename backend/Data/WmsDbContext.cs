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
    public DbSet<Plant> Plants => Set<Plant>();
    public DbSet<AssetCategory> AssetCategories => Set<AssetCategory>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<CategoryStockRule> CategoryStockRules => Set<CategoryStockRule>();
    public DbSet<StockRuleAudit> StockRuleAudits => Set<StockRuleAudit>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<MaintenancePlan> MaintenancePlans => Set<MaintenancePlan>();
    public DbSet<MaintenancePlanMaterial> MaintenancePlanMaterials => Set<MaintenancePlanMaterial>();
    public DbSet<MaintenanceHistory> MaintenanceHistories => Set<MaintenanceHistory>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderAttachment> WorkOrderAttachments => Set<WorkOrderAttachment>();
    public DbSet<WorkOrderLog> WorkOrderLogs => Set<WorkOrderLog>();
    public DbSet<StockRequest> StockRequests => Set<StockRequest>();
    public DbSet<StockRequestItem> StockRequestItems => Set<StockRequestItem>();
    public DbSet<StockRequestLog> StockRequestLogs => Set<StockRequestLog>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<PurchaseRequestLine> PurchaseRequestLines => Set<PurchaseRequestLine>();
    public DbSet<PurchaseApproval> PurchaseApprovals => Set<PurchaseApproval>();
    public DbSet<PurchaseRequestLog> PurchaseRequestLogs => Set<PurchaseRequestLog>();
    public DbSet<SupplierEmailLog> SupplierEmailLogs => Set<SupplierEmailLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Username).IsUnique();
            e.HasOne(u => u.Warehouse).WithMany(w => w.Users).HasForeignKey(u => u.WarehouseId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(u => u.Plant).WithMany(p => p.Users).HasForeignKey(u => u.PlantId).OnDelete(DeleteBehavior.SetNull);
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
            e.HasOne(w => w.Plant).WithMany(p => p.Warehouses).HasForeignKey(w => w.PlantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Plant>(e =>
        {
            e.HasIndex(p => p.Code).IsUnique();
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
        });

        modelBuilder.Entity<InventoryItem>(e =>
        {
            e.HasIndex(i => i.Sku).IsUnique();
            e.HasOne(i => i.Warehouse).WithMany(w => w.InventoryItems).HasForeignKey(i => i.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StockRuleAudit>(e =>
        {
            e.HasIndex(a => a.BatchId);
            e.HasOne(a => a.Item).WithMany().HasForeignKey(a => a.ItemId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CategoryStockRule>(e =>
        {
            e.HasKey(r => r.CategoryKey);
            e.HasOne(r => r.UpdatedBy).WithMany().HasForeignKey(r => r.UpdatedById).OnDelete(DeleteBehavior.SetNull);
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

        modelBuilder.Entity<MaintenancePlanMaterial>(e =>
        {
            e.HasIndex(m => new { m.PlanId, m.InventoryItemId }).IsUnique();
            e.HasOne(m => m.Plan).WithMany(p => p.Materials).HasForeignKey(m => m.PlanId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.InventoryItem).WithMany().HasForeignKey(m => m.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseRequest>(e =>
        {
            e.HasOne(p => p.MaintenancePlan).WithMany().HasForeignKey(p => p.MaintenancePlanId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(p => p.MaintenancePlanMaterial).WithMany(m => m.PurchaseRequests).HasForeignKey(p => p.MaintenancePlanMaterialId).OnDelete(DeleteBehavior.SetNull);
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

        modelBuilder.Entity<StockRequest>(e =>
        {
            e.HasIndex(r => r.RequestNumber).IsUnique();
            e.HasIndex(r => new { r.WarehouseId, r.Status });
            e.HasOne(r => r.Requester).WithMany().HasForeignKey(r => r.RequesterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Warehouse).WithMany().HasForeignKey(r => r.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Item).WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(r => r.ProcessedBy).WithMany().HasForeignKey(r => r.ProcessedById).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<StockRequestItem>(e =>
        {
            e.HasIndex(i => new { i.StockRequestId, i.Id });
            e.HasOne(i => i.StockRequest).WithMany(r => r.Items).HasForeignKey(i => i.StockRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Item).WithMany().HasForeignKey(i => i.ItemId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<StockRequestLog>(e =>
        {
            e.HasOne(l => l.StockRequest).WithMany(r => r.Logs).HasForeignKey(l => l.StockRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.StockRequestItem).WithMany().HasForeignKey(l => l.StockRequestItemId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PurchaseRequest>(e =>
        {
            e.HasIndex(r => r.RequestNumber).IsUnique();
            e.HasIndex(r => r.VerificationToken).IsUnique().HasFilter("\"VerificationToken\" IS NOT NULL");
            e.HasIndex(r => new { r.WarehouseId, r.Status });
            e.HasIndex(r => r.StockRequestItemId).IsUnique().HasFilter("\"StockRequestItemId\" IS NOT NULL AND \"Status\" NOT IN ('rejected', 'received')");
            e.HasOne(r => r.StockRequest).WithMany(s => s.PurchaseRequests).HasForeignKey(r => r.StockRequestId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.StockRequestItem).WithMany(i => i.PurchaseRequests).HasForeignKey(r => r.StockRequestItemId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(r => r.RequestedBy).WithMany().HasForeignKey(r => r.RequestedById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Warehouse).WithMany().HasForeignKey(r => r.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Item).WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(r => r.Approver).WithMany().HasForeignKey(r => r.ApproverId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(r => r.Lines).WithOne(l => l.PurchaseRequest).HasForeignKey(l => l.PurchaseRequestId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PurchaseRequestLine>(e =>
        {
            e.HasIndex(l => new { l.PurchaseRequestId, l.Id });
            e.HasIndex(l => l.ActiveReorderItemKey).IsUnique().HasFilter("\"ActiveReorderItemKey\" IS NOT NULL");
            e.HasOne(l => l.Item).WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PurchaseApproval>(e =>
        {
            e.HasOne(a => a.PurchaseRequest).WithMany(r => r.Approvals).HasForeignKey(a => a.PurchaseRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Approver).WithMany().HasForeignKey(a => a.ApproverId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseRequestLog>(e =>
        {
            e.HasOne(l => l.PurchaseRequest).WithMany(r => r.Logs).HasForeignKey(l => l.PurchaseRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SupplierEmailLog>(e =>
        {
            e.HasOne(l => l.PurchaseRequest).WithMany(r => r.EmailLogs).HasForeignKey(l => l.PurchaseRequestId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
