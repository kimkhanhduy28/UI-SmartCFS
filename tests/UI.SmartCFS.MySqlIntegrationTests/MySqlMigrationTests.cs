using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.MySqlIntegrationTests;

public sealed class MySqlMigrationTests
{
    [Fact]
    public async Task FreshMySqlDatabaseAppliesAllMigrationsAndCreatesInventoryUniquenessIndexes()
    {
        var connectionString = Environment.GetEnvironmentVariable("SMARTCFS_MYSQL_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "SMARTCFS_MYSQL_TEST_CONNECTION must point to a disposable, dedicated integration-test database.");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(connectionString!)
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();

        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Contains("20261211093638_InitialCreate", applied);
        Assert.Contains("20261212000000_InventoryCountUniqueness", applied);

        var countCodeIndex = await ReadIndexAsync(db, "InventoryCounts",
            "IX_InventoryCounts_CountCode");
        var countLineIndex = await ReadIndexAsync(db, "InventoryCountDetails",
            "IX_InventoryCountDetails_InventoryCountId_CargoId_LocationId");

        Assert.Equal(new[] { ("CountCode", 0L) }, countCodeIndex);
        Assert.Equal(new[]
        {
            ("InventoryCountId", 0L),
            ("CargoId", 0L),
            ("LocationId", 0L)
        }, countLineIndex);

        // A second migration pass must be idempotent and leave the same migration history.
        await db.Database.MigrateAsync();
        Assert.Equal(applied, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
    }

    private static async Task<List<(string ColumnName, long NonUnique)>> ReadIndexAsync(
        AppDbContext db, string table, string index)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"SHOW INDEX FROM `{table}` WHERE Key_name = '{index}' ORDER BY Seq_in_index";
        if (command.Connection!.State != System.Data.ConnectionState.Open)
            await command.Connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<(string ColumnName, long NonUnique)>();
        while (await reader.ReadAsync())
            rows.Add((reader.GetString(reader.GetOrdinal("Column_name")),
                Convert.ToInt64(reader["Non_unique"])));
        return rows;
    }
}