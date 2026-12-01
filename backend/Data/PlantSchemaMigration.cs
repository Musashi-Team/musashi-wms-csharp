using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MusashiWms.Api.Data;

public static class PlantSchemaMigration
{
    public static async Task MigrateAsync(WmsDbContext db)
    {
        var tableExistsQuery = db.Database.IsSqlite()
            ? "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @tableName"
            : db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL"
                ? "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = current_schema() AND table_name = @tableName"
                : throw new InvalidOperationException($"Database provider '{db.Database.ProviderName}' is not supported by the plant schema migration.");
        var columnExistsQuery = db.Database.IsSqlite()
            ? "SELECT COUNT(*) FROM pragma_table_info(@tableName) WHERE name = @columnName"
            : "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = @tableName AND column_name = @columnName";

        await db.Database.OpenConnectionAsync();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var connection = db.Database.GetDbConnection();
            var dbTransaction = transaction.GetDbTransaction();

            var legacyTableExists = await ExistsAsync(connection, dbTransaction, tableExistsQuery, "warehouse_zones");
            var plantTableExists = await ExistsAsync(connection, dbTransaction, tableExistsQuery, "plants");
            if (legacyTableExists && plantTableExists)
                throw new InvalidOperationException("Both 'warehouse_zones' and 'plants' tables exist. Resolve the duplicate tables before starting the application.");
            if (legacyTableExists)
            {
                await using var rename = connection.CreateCommand();
                rename.Transaction = dbTransaction;
                rename.CommandText = "ALTER TABLE \"warehouse_zones\" RENAME TO \"plants\"";
                await rename.ExecuteNonQueryAsync();
            }

            if (!await ExistsAsync(connection, dbTransaction, tableExistsQuery, "users"))
                throw new InvalidOperationException("The 'users' table is missing; the plant schema migration cannot continue.");

            if (!await ColumnExistsAsync(connection, dbTransaction, columnExistsQuery, "users", "PlantId"))
            {
                await using var addColumn = connection.CreateCommand();
                addColumn.Transaction = dbTransaction;
                addColumn.CommandText = "ALTER TABLE \"users\" ADD COLUMN \"PlantId\" INTEGER NULL REFERENCES \"plants\"(\"Id\") ON DELETE SET NULL";
                await addColumn.ExecuteNonQueryAsync();
            }

            await using var createIndex = connection.CreateCommand();
            createIndex.Transaction = dbTransaction;
            createIndex.CommandText = "CREATE INDEX IF NOT EXISTS \"IX_users_PlantId\" ON \"users\" (\"PlantId\")";
            await createIndex.ExecuteNonQueryAsync();

            await transaction.CommitAsync();
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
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
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@tableName";
        parameter.Value = tableName;
        command.Parameters.Add(parameter);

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
        var tableParameter = command.CreateParameter();
        tableParameter.ParameterName = "@tableName";
        tableParameter.Value = tableName;
        command.Parameters.Add(tableParameter);
        var columnParameter = command.CreateParameter();
        columnParameter.ParameterName = "@columnName";
        columnParameter.Value = columnName;
        command.Parameters.Add(columnParameter);

        return Convert.ToInt64(await command.ExecuteScalarAsync()) > 0;
    }
}
