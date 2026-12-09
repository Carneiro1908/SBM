using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace SBM.BprApi.Data;

public static class BakeryDatabaseReadiness
{
    public static async Task<bool> IsReadyAsync(BakeryDbContext db, CancellationToken ct)
    {
        if (!await db.Database.CanConnectAsync(ct))
            return false;

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = """
                SELECT table_name, column_name
                FROM information_schema.columns
                WHERE table_schema = current_schema();
                """;
            var actual = new HashSet<(string Table, string Column)>();
            await using (var reader = await command.ExecuteReaderAsync(ct))
                while (await reader.ReadAsync(ct))
                    actual.Add((reader.GetString(0), reader.GetString(1)));

            return RequiredColumns(db).All(actual.Contains);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static IEnumerable<(string Table, string Column)> RequiredColumns(BakeryDbContext db)
    {
        foreach (var entity in db.Model.GetEntityTypes())
        {
            var tableName = entity.GetTableName();
            if (tableName is null)
                continue;
            var table = StoreObjectIdentifier.Table(tableName, entity.GetSchema());
            foreach (var property in entity.GetProperties())
            {
                var columnName = property.GetColumnName(table);
                if (columnName is not null)
                    yield return (tableName, columnName);
            }
        }
    }
}
