using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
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

        // Verify the unique CountCode index rejects duplicate writes at the MySQL boundary.
        var warehouseId = Guid.NewGuid();
        await ExecuteAsync(db, """
            INSERT INTO Warehouses (Id, WarehouseCode, WarehouseName, TotalArea, IsActive, CreatedAt)
            VALUES (@id, 'MYSQL-TEST-WH', 'MySQL Integration Warehouse', 100, 1, UTC_TIMESTAMP(6))
            """, ("@id", warehouseId.ToString()));
        await ExecuteAsync(db, """
            INSERT INTO InventoryCounts (Id, CountCode, WarehouseId, CountDate, Status, CreatedAt)
            VALUES (@id, 'MYSQL-COUNT-DUP', @warehouseId, UTC_TIMESTAMP(6), 'Pending', UTC_TIMESTAMP(6))
            """, ("@id", Guid.NewGuid().ToString()), ("@warehouseId", warehouseId.ToString()));
        await Assert.ThrowsAsync<MySqlException>(() => ExecuteAsync(db, """
            INSERT INTO InventoryCounts (Id, CountCode, WarehouseId, CountDate, Status, CreatedAt)
            VALUES (@id, 'MYSQL-COUNT-DUP', @warehouseId, UTC_TIMESTAMP(6), 'Pending', UTC_TIMESTAMP(6))
            """, ("@id", Guid.NewGuid().ToString()), ("@warehouseId", warehouseId.ToString())));

        // A second migration pass must be idempotent and leave the same migration history.
        await db.Database.MigrateAsync();
        Assert.Equal(applied, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
    }

    private static async Task<int> ExecuteAsync(
        AppDbContext db, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }
        if (command.Connection!.State != System.Data.ConnectionState.Open)
            await command.Connection.OpenAsync();
        return await command.ExecuteNonQueryAsync();
    }

    private static async Task<List<(string ColumnName, long NonUnique)>> ReadIndexAsync(
        AppDbContext db, string table, string index)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT COLUMN_NAME, NON_UNIQUE
            FROM information_schema.statistics
            WHERE TABLE_SCHEMA = DATABASE()
              AND TABLE_NAME = @table
              AND INDEX_NAME = @index
            ORDER BY SEQ_IN_INDEX
            """;
        var tableParameter = command.CreateParameter();
        tableParameter.ParameterName = "@table";
        tableParameter.Value = table;
        command.Parameters.Add(tableParameter);
        var indexParameter = command.CreateParameter();
        indexParameter.ParameterName = "@index";
        indexParameter.Value = index;
        command.Parameters.Add(indexParameter);
        if (command.Connection!.State != System.Data.ConnectionState.Open)
            await command.Connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<(string ColumnName, long NonUnique)>();
        while (await reader.ReadAsync())
            rows.Add((reader.GetString(reader.GetOrdinal("COLUMN_NAME")),
                Convert.ToInt64(reader["NON_UNIQUE"])));
        return rows;
    }
}