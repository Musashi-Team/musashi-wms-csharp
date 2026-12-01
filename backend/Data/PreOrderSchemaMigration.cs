using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MusashiWms.Api.Data;

public static class PreOrderSchemaMigration
{
    private static readonly (string LegacyName, string CurrentName)[] TableRenames =
    [
        ("work_orders", "pre_orders"),
        ("work_order_attachments", "pre_order_attachments"),
        ("work_order_logs", "pre_order_logs")
    ];

    public static async Task MigrateAsync(WmsDbContext db)
    {
        var tableExistsQuery = db.Database.IsSqlite()
            ? "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @tableName"
            : db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL"
                ? "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = current_schema() AND table_name = @tableName"
                : throw new InvalidOperationException($"Database provider '{db.Database.ProviderName}' is not supported by the pre-order schema migration.");

        await db.Database.OpenConnectionAsync();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var connection = db.Database.GetDbConnection();
            var dbTransaction = transaction.GetDbTransaction();

            foreach (var (legacyName, currentName) in TableRenames)
            {
                var legacyExists = await TableExistsAsync(connection, dbTransaction, tableExistsQuery, legacyName);
                var currentExists = await TableExistsAsync(connection, dbTransaction, tableExistsQuery, currentName);

                if (legacyExists && currentExists)
                    throw new InvalidOperationException($"Both legacy table '{legacyName}' and pre-order table '{currentName}' exist. Resolve the duplicate tables before starting the application.");

                if (!legacyExists) continue;

                await using var command = connection.CreateCommand();
                command.Transaction = dbTransaction;
                command.CommandText = $"ALTER TABLE \"{legacyName}\" RENAME TO \"{currentName}\"";
                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static async Task<bool> TableExistsAsync(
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

        var count = Convert.ToInt64(await command.ExecuteScalarAsync());
        return count > 0;
    }
}
