using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MusashiWms.Api.Data;

public static class PlantHierarchyMigration
{
    public static async Task MigrateAsync(WmsDbContext db)
    {
        var sqlite = db.Database.IsSqlite();
        var tableExistsQuery = sqlite
            ? "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @tableName"
            : db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL"
                ? "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = current_schema() AND table_name = @tableName"
                : throw new InvalidOperationException($"Database provider '{db.Database.ProviderName}' is not supported by the plant hierarchy migration.");
        var columnExistsQuery = sqlite
            ? "SELECT COUNT(*) FROM pragma_table_info(@tableName) WHERE name = @columnName"
            : "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = @tableName AND column_name = @columnName";

        await db.Database.OpenConnectionAsync();
        try
        {
            var connection = db.Database.GetDbConnection();
            if (sqlite)
                await ExecuteAsync(connection, null, "PRAGMA foreign_keys = OFF");

            await using var transaction = await db.Database.BeginTransactionAsync();
            var dbTransaction = transaction.GetDbTransaction();

            if (!await ExistsAsync(connection, dbTransaction, tableExistsQuery, "plants")
                || !await ExistsAsync(connection, dbTransaction, tableExistsQuery, "warehouses"))
                throw new InvalidOperationException("The plants and warehouses tables must exist before the plant hierarchy migration can run.");

            if (!await ColumnExistsAsync(connection, dbTransaction, columnExistsQuery, "plants", "Address"))
                await ExecuteAsync(connection, dbTransaction, "ALTER TABLE \"plants\" ADD COLUMN \"Address\" TEXT NOT NULL DEFAULT ''");

            if (!await ColumnExistsAsync(connection, dbTransaction, columnExistsQuery, "warehouses", "PlantId"))
                await ExecuteAsync(connection, dbTransaction, "ALTER TABLE \"warehouses\" ADD COLUMN \"PlantId\" INTEGER NULL REFERENCES \"plants\"(\"Id\") ON DELETE RESTRICT");

            await MapMaintenanceWarehouseAsync(connection, dbTransaction);
            await AlignUsersToWarehousePlantAsync(connection, dbTransaction);

            if (sqlite)
            {
                if (await ColumnExistsAsync(connection, dbTransaction, columnExistsQuery, "plants", "WarehouseId")
                    || await ColumnExistsAsync(connection, dbTransaction, columnExistsQuery, "plants", "Description"))
                    await RebuildPlantsAsync(connection, dbTransaction);
                if (await ColumnExistsAsync(connection, dbTransaction, columnExistsQuery, "warehouses", "Address"))
                    await RebuildWarehousesAsync(connection, dbTransaction);
            }
            else
            {
                await ExecuteAsync(connection, dbTransaction, "ALTER TABLE \"plants\" DROP COLUMN IF EXISTS \"WarehouseId\" CASCADE");
                await ExecuteAsync(connection, dbTransaction, "ALTER TABLE \"plants\" DROP COLUMN IF EXISTS \"Description\" CASCADE");
                await ExecuteAsync(connection, dbTransaction, "ALTER TABLE \"warehouses\" DROP COLUMN IF EXISTS \"Address\" CASCADE");
            }

            await ExecuteAsync(connection, dbTransaction, "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_plants_Code\" ON \"plants\" (\"Code\")");
            await ExecuteAsync(connection, dbTransaction, "CREATE INDEX IF NOT EXISTS \"IX_warehouses_PlantId\" ON \"warehouses\" (\"PlantId\")");

            await transaction.CommitAsync();
        }
        finally
        {
            if (sqlite)
            {
                var connection = db.Database.GetDbConnection();
                if (connection.State == System.Data.ConnectionState.Open)
                    await ExecuteAsync(connection, null, "PRAGMA foreign_keys = ON");
            }
            await db.Database.CloseConnectionAsync();
        }
    }

    private static async Task MapMaintenanceWarehouseAsync(DbConnection connection, DbTransaction transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE "warehouses"
            SET "PlantId" = (SELECT "Id" FROM "plants" WHERE "Code" = @plantCode LIMIT 1)
            WHERE "Code" = @warehouseCode AND "PlantId" IS NULL
              AND EXISTS (SELECT 1 FROM "plants" WHERE "Code" = @plantCode)
            """;
        AddParameter(command, "@plantCode", "6410");
        AddParameter(command, "@warehouseCode", "1050");
        await command.ExecuteNonQueryAsync();
    }

    private static async Task AlignUsersToWarehousePlantAsync(DbConnection connection, DbTransaction transaction)
    {
        await ExecuteAsync(connection, transaction, """
            UPDATE "users"
            SET "PlantId" = (
                SELECT "PlantId" FROM "warehouses"
                WHERE "warehouses"."Id" = "users"."WarehouseId"
            )
            WHERE "WarehouseId" IS NOT NULL
              AND EXISTS (
                  SELECT 1 FROM "warehouses"
                  WHERE "warehouses"."Id" = "users"."WarehouseId"
                    AND "warehouses"."PlantId" IS NOT NULL
              )
            """);
    }

    private static async Task RebuildPlantsAsync(DbConnection connection, DbTransaction transaction)
    {
        await ExecuteAsync(connection, transaction, """
            CREATE TABLE "plants_hierarchy_new" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_plants" PRIMARY KEY AUTOINCREMENT,
                "Name" TEXT NOT NULL,
                "Code" TEXT NOT NULL,
                "Address" TEXT NOT NULL DEFAULT ''
            )
            """);
        await ExecuteAsync(connection, transaction, """
            INSERT INTO "plants_hierarchy_new" ("Id", "Name", "Code", "Address")
            SELECT "Id", "Name", "Code", "Address" FROM "plants"
            """);
        await ExecuteAsync(connection, transaction, "DROP TABLE \"plants\"");
        await ExecuteAsync(connection, transaction, "ALTER TABLE \"plants_hierarchy_new\" RENAME TO \"plants\"");
    }

    private static async Task RebuildWarehousesAsync(DbConnection connection, DbTransaction transaction)
    {
        await ExecuteAsync(connection, transaction, """
            CREATE TABLE "warehouses_hierarchy_new" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_warehouses" PRIMARY KEY AUTOINCREMENT,
                "Name" TEXT NOT NULL,
                "Code" TEXT NOT NULL,
                "PlantId" INTEGER NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                CONSTRAINT "FK_warehouses_plants_PlantId"
                    FOREIGN KEY ("PlantId") REFERENCES "plants" ("Id") ON DELETE RESTRICT
            )
            """);
        await ExecuteAsync(connection, transaction, """
            INSERT INTO "warehouses_hierarchy_new" ("Id", "Name", "Code", "PlantId", "IsActive", "CreatedAt")
            SELECT "Id", "Name", "Code", "PlantId", "IsActive", "CreatedAt" FROM "warehouses"
            """);
        await ExecuteAsync(connection, transaction, "DROP TABLE \"warehouses\"");
        await ExecuteAsync(connection, transaction, "ALTER TABLE \"warehouses_hierarchy_new\" RENAME TO \"warehouses\"");
        await ExecuteAsync(connection, transaction, "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_warehouses_Code\" ON \"warehouses\" (\"Code\")");
    }

    private static async Task<bool> ExistsAsync(
        DbConnection connection,
        DbTransaction transaction,
        string query,
        string tableName)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = query;
        AddParameter(command, "@tableName", tableName);
        return Convert.ToInt64(await command.ExecuteScalarAsync()) > 0;
    }

    private static async Task<bool> ColumnExistsAsync(
        DbConnection connection,
        DbTransaction transaction,
        string query,
        string tableName,
        string columnName)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = query;
        AddParameter(command, "@tableName", tableName);
        AddParameter(command, "@columnName", columnName);
        return Convert.ToInt64(await command.ExecuteScalarAsync()) > 0;
    }

    private static async Task ExecuteAsync(DbConnection connection, DbTransaction? transaction, string sql)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
