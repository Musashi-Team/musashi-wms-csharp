using Microsoft.EntityFrameworkCore;

namespace MusashiWms.Api.Data;

public static class MaintenanceSchemaMigration
{
    public static async Task ApplyAsync(WmsDbContext db)
    {
        await EnsureNotificationColumnAsync(db, "DedupKey", "TEXT NULL");
        await EnsureNotificationColumnAsync(db, "IsDeleted", "INTEGER NOT NULL DEFAULT 0");
        await EnsureNotificationColumnAsync(db, "IsDismissed", "INTEGER NOT NULL DEFAULT 0");

        await EnsurePlanColumnAsync(db, "MachineNumber", "TEXT NOT NULL DEFAULT ''");
        await EnsurePlanColumnAsync(db, "MachineName", "TEXT NOT NULL DEFAULT ''");
        await EnsurePlanColumnAsync(db, "Factory", "TEXT NOT NULL DEFAULT ''");
        await EnsurePlanColumnAsync(db, "ExecutionStatus", "TEXT NOT NULL DEFAULT 'scheduled'");
        await EnsurePlanColumnAsync(db, "ScheduledAt", "TEXT NULL");

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "maintenance_plan_materials" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_maintenance_plan_materials" PRIMARY KEY AUTOINCREMENT,
                "PlanId" INTEGER NOT NULL,
                "InventoryItemId" INTEGER NOT NULL,
                "QuantityRequired" INTEGER NOT NULL,
                "AllocatedQuantity" INTEGER NOT NULL DEFAULT 0,
                "ReceivedQuantity" INTEGER NOT NULL DEFAULT 0,
                "MaterialStatus" TEXT NOT NULL DEFAULT 'pending_allocation',
                "IsAllocated" INTEGER NOT NULL DEFAULT 0,
                CONSTRAINT "FK_maintenance_plan_materials_maintenance_plans_PlanId"
                    FOREIGN KEY ("PlanId") REFERENCES "maintenance_plans" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_maintenance_plan_materials_inventory_items_InventoryItemId"
                    FOREIGN KEY ("InventoryItemId") REFERENCES "inventory_items" ("Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_maintenance_plan_materials_PlanId_InventoryItemId"
                ON "maintenance_plan_materials" ("PlanId", "InventoryItemId");
            """);

        await EnsureMaterialColumnAsync(db, "AllocatedQuantity", "INTEGER NOT NULL DEFAULT 0");
        await EnsureMaterialColumnAsync(db, "ReceivedQuantity", "INTEGER NOT NULL DEFAULT 0");
        await EnsureMaterialColumnAsync(db, "MaterialStatus", "TEXT NOT NULL DEFAULT 'pending_allocation'");
        await EnsureMaterialColumnAsync(db, "IsAllocated", "INTEGER NOT NULL DEFAULT 0");
        await EnsurePurchaseRequestColumnAsync(db, "MaintenancePlanId", "INTEGER NULL");
        await EnsurePurchaseRequestColumnAsync(db, "MaintenancePlanMaterialId", "INTEGER NULL");
    }

    private static Task EnsureNotificationColumnAsync(WmsDbContext db, string name, string type) =>
        EnsureColumnAsync(db, "notifications", name, type);

    private static Task EnsurePlanColumnAsync(WmsDbContext db, string name, string type) =>
        EnsureColumnAsync(db, "maintenance_plans", name, type);
    private static Task EnsureMaterialColumnAsync(WmsDbContext db, string name, string type) =>
        EnsureColumnAsync(db, "maintenance_plan_materials", name, type);
    private static Task EnsurePurchaseRequestColumnAsync(WmsDbContext db, string name, string type) =>
        EnsureColumnAsync(db, "purchase_requests", name, type);

    private static async Task EnsureColumnAsync(WmsDbContext db, string table, string column, string type)
    {
        var exists = await db.Database.SqlQueryRaw<int>(
            $"SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('{table}') WHERE name = '{column}'")
            .SingleAsync();
        if (exists == 0)
            await db.Database.ExecuteSqlRawAsync($"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {type}");
    }
}
