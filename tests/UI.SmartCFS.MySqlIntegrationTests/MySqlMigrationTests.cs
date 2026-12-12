using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using UI.SmartCFS.Infrastructure.Persistence;
using UI.SmartCFS.Infrastructure.Features.Outbound;
using UI.SmartCFS.Application.Features.Outbound.DTOs;
using UI.SmartCFS.Infrastructure.Features.Inventory;
using UI.SmartCFS.Application.Features.Inventory.DTOs;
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

        // Verify the composite unique index rejects a duplicate cargo/location line in one count.
        var customerId = Guid.NewGuid();
        var shipmentId = Guid.NewGuid();
        var cargoId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var countId = Guid.NewGuid();

        await ExecuteAsync(db, """
            INSERT INTO Customers (Id, CustomerCode, CompanyName, IsActive, CreatedAt)
            VALUES (@id, 'MYSQL-TEST-CUST', 'MySQL Integration Customer', 1, UTC_TIMESTAMP(6))
            """, ("@id", customerId.ToString()));
        await ExecuteAsync(db, """
            INSERT INTO Shipments (Id, ShipmentCode, CustomerId, CargoType, Status, CreatedAt)
            VALUES (@id, 'MYSQL-TEST-SHIP', @customerId, 'LCL', 'Expected', UTC_TIMESTAMP(6))
            """, ("@id", shipmentId.ToString()), ("@customerId", customerId.ToString()));
        await ExecuteAsync(db, """
            INSERT INTO Cargoes (Id, CargoCode, ShipmentId, CargoName, Quantity, Unit, CreatedAt)
            VALUES (@id, 'MYSQL-TEST-CARGO', @shipmentId, 'Integration Cargo', 10, 'PCS', UTC_TIMESTAMP(6))
            """, ("@id", cargoId.ToString()), ("@shipmentId", shipmentId.ToString()));
        await ExecuteAsync(db, """
            INSERT INTO WarehouseZones (Id, WarehouseId, ZoneCode, ZoneName, IsActive, CreatedAt)
            VALUES (@id, @warehouseId, 'MYSQL-TEST-ZONE', 'Integration Zone', 1, UTC_TIMESTAMP(6))
            """, ("@id", zoneId.ToString()), ("@warehouseId", warehouseId.ToString()));
        await ExecuteAsync(db, """
            INSERT INTO WarehouseLocations (Id, ZoneId, LocationCode, IsActive, CreatedAt)
            VALUES (@id, @zoneId, 'MYSQL-TEST-LOC', 1, UTC_TIMESTAMP(6))
            """, ("@id", locationId.ToString()), ("@zoneId", zoneId.ToString()));
        await ExecuteAsync(db, """
            INSERT INTO InventoryCounts (Id, CountCode, WarehouseId, LocationId, CountDate, Status, CreatedAt)
            VALUES (@id, 'MYSQL-COMPOSITE-COUNT', @warehouseId, @locationId, UTC_TIMESTAMP(6), 'Pending', UTC_TIMESTAMP(6))
            """, ("@id", countId.ToString()), ("@warehouseId", warehouseId.ToString()),
            ("@locationId", locationId.ToString()));
        await ExecuteAsync(db, """
            INSERT INTO InventoryCountDetails (Id, InventoryCountId, CargoId, LocationId, SystemQuantity, ActualQuantity, CreatedAt)
            VALUES (@id, @countId, @cargoId, @locationId, 10, 10, UTC_TIMESTAMP(6))
            """, ("@id", Guid.NewGuid().ToString()), ("@countId", countId.ToString()),
            ("@cargoId", cargoId.ToString()), ("@locationId", locationId.ToString()));
        await Assert.ThrowsAsync<MySqlException>(() => ExecuteAsync(db, """
            INSERT INTO InventoryCountDetails (Id, InventoryCountId, CargoId, LocationId, SystemQuantity, ActualQuantity, CreatedAt)
            VALUES (@id, @countId, @cargoId, @locationId, 10, 10, UTC_TIMESTAMP(6))
            """, ("@id", Guid.NewGuid().ToString()), ("@countId", countId.ToString()),
            ("@cargoId", cargoId.ToString()), ("@locationId", locationId.ToString())));

        // A second migration pass must be idempotent and leave the same migration history.
        await db.Database.MigrateAsync();
        Assert.Equal(applied, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
    }

    [Fact]
    public async Task ConcurrentPickingReservationsCannotReserveMoreThanAvailableStock()
    {
        var connectionString = Environment.GetEnvironmentVariable("SMARTCFS_MYSQL_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var warehouseId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var shipmentId = Guid.NewGuid();
        var cargoId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var orderDetailId = Guid.NewGuid();
        var balanceId = Guid.NewGuid();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(connectionString!)
            .Options;
        await using (var seed = new AppDbContext(options))
        {
            await seed.Database.MigrateAsync();
            await ExecuteAsync(seed, """
                INSERT INTO Warehouses (Id, WarehouseCode, WarehouseName, TotalArea, IsActive, CreatedAt)
                VALUES (@id, @code, 'Concurrent Reservation Warehouse', 100, 1, UTC_TIMESTAMP(6))
                """, ("@id", warehouseId.ToString()), ("@code", $"MYSQL-WH-{warehouseId:N}"));
            await ExecuteAsync(seed, """
                INSERT INTO Customers (Id, CustomerCode, CompanyName, IsActive, CreatedAt)
                VALUES (@id, @code, 'Concurrent Reservation Customer', 1, UTC_TIMESTAMP(6))
                """, ("@id", customerId.ToString()), ("@code", $"MYSQL-CU-{customerId:N}"));
            await ExecuteAsync(seed, """
                INSERT INTO Shipments (Id, ShipmentCode, CustomerId, CargoType, Status, CreatedAt)
                VALUES (@id, @code, @customerId, 'LCL', 'Expected', UTC_TIMESTAMP(6))
                """, ("@id", shipmentId.ToString()), ("@code", $"MYSQL-SH-{shipmentId:N}"),
                ("@customerId", customerId.ToString()));
            await ExecuteAsync(seed, """
                INSERT INTO Cargoes (Id, CargoCode, ShipmentId, CargoName, Quantity, Unit, CreatedAt)
                VALUES (@id, @code, @shipmentId, 'Concurrency Test Cargo', 10, 'PCS', UTC_TIMESTAMP(6))
                """, ("@id", cargoId.ToString()), ("@code", $"MYSQL-CA-{cargoId:N}"),
                ("@shipmentId", shipmentId.ToString()));
            await ExecuteAsync(seed, """
                INSERT INTO WarehouseZones (Id, WarehouseId, ZoneCode, ZoneName, IsActive, CreatedAt)
                VALUES (@id, @warehouseId, @code, 'Concurrency Test Zone', 1, UTC_TIMESTAMP(6))
                """, ("@id", zoneId.ToString()), ("@warehouseId", warehouseId.ToString()),
                ("@code", $"MYSQL-ZN-{zoneId:N}"));
            await ExecuteAsync(seed, """
                INSERT INTO WarehouseLocations (Id, ZoneId, LocationCode, IsActive, CreatedAt)
                VALUES (@id, @zoneId, @code, 1, UTC_TIMESTAMP(6))
                """, ("@id", locationId.ToString()), ("@zoneId", zoneId.ToString()),
                ("@code", $"MYSQL-LO-{locationId:N}"));
            await ExecuteAsync(seed, """
                INSERT INTO OutboundOrders (Id, OrderCode, CustomerId, RequestedDate, Status, CreatedAt)
                VALUES (@id, @code, @customerId, UTC_TIMESTAMP(6), 'Approved', UTC_TIMESTAMP(6))
                """, ("@id", orderId.ToString()), ("@code", $"MYSQL-OO-{orderId:N}"),
                ("@customerId", customerId.ToString()));
            await ExecuteAsync(seed, """
                INSERT INTO OutboundOrderDetails
                    (Id, OutboundOrderId, CargoId, RequestedQuantity, ApprovedQuantity, ReleasedQuantity, Unit, CreatedAt)
                VALUES (@id, @orderId, @cargoId, 10, 10, 0, 'PCS', UTC_TIMESTAMP(6))
                """, ("@id", orderDetailId.ToString()), ("@orderId", orderId.ToString()),
                ("@cargoId", cargoId.ToString()));
            await ExecuteAsync(seed, """
                INSERT INTO InventoryBalances
                    (Id, CargoId, LocationId, QuantityOnHand, QuantityReserved, Status, LastUpdatedAt, CreatedAt)
                VALUES (@id, @cargoId, @locationId, 10, 0, 'Available', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6))
                """, ("@id", balanceId.ToString()), ("@cargoId", cargoId.ToString()),
                ("@locationId", locationId.ToString()));
        }

        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Exception?> TryReserveAsync(string taskCode)
        {
            await start.Task;
            try
            {
                await using var db = new AppDbContext(options);
                var service = new OutboundService(db);
                await service.CreatePickingTaskAsync(
                    new CreatePickingTaskRequest(taskCode, orderId, cargoId, locationId, 6, null, null),
                    CancellationToken.None);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var first = TryReserveAsync($"MYSQL-PICK-{Guid.NewGuid():N}");
        var second = TryReserveAsync($"MYSQL-PICK-{Guid.NewGuid():N}");
        start.SetResult(true);
        var results = await Task.WhenAll(first, second);

        Assert.Single(results, x => x is null);
        var rejected = results.Single(x => x is not null)!;
        Assert.True(IsExpectedConcurrencyConflict(rejected),
            $"Unexpected concurrent reservation failure: {rejected}");
        await using var verify = new AppDbContext(options);
        var balance = await verify.InventoryBalances.SingleAsync(x => x.Id == balanceId);
        Assert.Equal(10m, balance.QuantityOnHand);
        Assert.Equal(6m, balance.QuantityReserved);
        Assert.Equal(4m, balance.QuantityAvailable);
        Assert.Equal(1, await verify.PickingTasks.CountAsync(x => x.OutboundOrderId == orderId));
    }


    [Fact]
    public async Task ConcurrentTransfersCannotMoveMoreThanAvailableStock()
    {
        var connectionString = Environment.GetEnvironmentVariable("SMARTCFS_MYSQL_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var warehouseId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var shipmentId = Guid.NewGuid();
        var cargoId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        var sourceLocationId = Guid.NewGuid();
        var targetLocationId = Guid.NewGuid();
        var balanceId = Guid.NewGuid();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(connectionString!)
            .Options;
        await using (var seed = new AppDbContext(options))
        {
            await seed.Database.MigrateAsync();
            await ExecuteAsync(seed, """
                INSERT INTO Warehouses (Id, WarehouseCode, WarehouseName, TotalArea, IsActive, CreatedAt)
                VALUES (@id, @code, 'Concurrent Transfer Warehouse', 100, 1, UTC_TIMESTAMP(6))
                """, ("@id", warehouseId.ToString()), ("@code", $"MYSQL-WH-{warehouseId:N}"));
            await ExecuteAsync(seed, """
                INSERT INTO Customers (Id, CustomerCode, CompanyName, IsActive, CreatedAt)
                VALUES (@id, @code, 'Concurrent Transfer Customer', 1, UTC_TIMESTAMP(6))
                """, ("@id", customerId.ToString()), ("@code", $"MYSQL-CU-{customerId:N}"));
            await ExecuteAsync(seed, """
                INSERT INTO Shipments (Id, ShipmentCode, CustomerId, CargoType, Status, CreatedAt)
                VALUES (@id, @code, @customerId, 'LCL', 'Expected', UTC_TIMESTAMP(6))
                """, ("@id", shipmentId.ToString()), ("@code", $"MYSQL-SH-{shipmentId:N}"),
                ("@customerId", customerId.ToString()));
            await ExecuteAsync(seed, """
                INSERT INTO Cargoes (Id, CargoCode, ShipmentId, CargoName, Quantity, Unit, CreatedAt)
                VALUES (@id, @code, @shipmentId, 'Concurrent Transfer Cargo', 10, 'PCS', UTC_TIMESTAMP(6))
                """, ("@id", cargoId.ToString()), ("@code", $"MYSQL-CA-{cargoId:N}"),
                ("@shipmentId", shipmentId.ToString()));
            await ExecuteAsync(seed, """
                INSERT INTO WarehouseZones (Id, WarehouseId, ZoneCode, ZoneName, IsActive, CreatedAt)
                VALUES (@id, @warehouseId, @code, 'Concurrent Transfer Zone', 1, UTC_TIMESTAMP(6))
                """, ("@id", zoneId.ToString()), ("@warehouseId", warehouseId.ToString()),
                ("@code", $"MYSQL-ZN-{zoneId:N}"));
            await ExecuteAsync(seed, """
                INSERT INTO WarehouseLocations (Id, ZoneId, LocationCode, IsActive, CreatedAt)
                VALUES (@sourceId, @zoneId, @sourceCode, 1, UTC_TIMESTAMP(6)),
                       (@targetId, @zoneId, @targetCode, 1, UTC_TIMESTAMP(6))
                """, ("@sourceId", sourceLocationId.ToString()), ("@zoneId", zoneId.ToString()),
                ("@sourceCode", $"MYSQL-SRC-{sourceLocationId:N}"),
                ("@targetId", targetLocationId.ToString()), ("@targetCode", $"MYSQL-DST-{targetLocationId:N}"));
            await ExecuteAsync(seed, """
                INSERT INTO InventoryBalances
                    (Id, CargoId, LocationId, QuantityOnHand, QuantityReserved, Status, LastUpdatedAt, CreatedAt)
                VALUES (@id, @cargoId, @locationId, 10, 0, 'Available', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6))
                """, ("@id", balanceId.ToString()), ("@cargoId", cargoId.ToString()),
                ("@locationId", sourceLocationId.ToString()));
        }

        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Exception?> TryTransferAsync(string reference)
        {
            await start.Task;
            try
            {
                await using var db = new AppDbContext(options);
                var service = new InventoryService(db);
                await service.CreateMovementAsync(
                    new CreateInventoryMovementRequest(cargoId, sourceLocationId, targetLocationId,
                        "TRANSFER", 6, reference, "MySQL concurrent transfer test"),
                    null, CancellationToken.None);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var first = TryTransferAsync($"MYSQL-TRANSFER-{Guid.NewGuid():N}");
        var second = TryTransferAsync($"MYSQL-TRANSFER-{Guid.NewGuid():N}");
        start.SetResult(true);
        var results = await Task.WhenAll(first, second);

        Assert.Single(results, x => x is null);
        var rejected = results.Single(x => x is not null)!;
        Assert.True(IsExpectedConcurrencyConflict(rejected),
            $"Unexpected concurrent transfer failure: {rejected}");

        await using var verify = new AppDbContext(options);
        var source = await verify.InventoryBalances.SingleAsync(
            x => x.CargoId == cargoId && x.LocationId == sourceLocationId);
        var destination = await verify.InventoryBalances.SingleAsync(
            x => x.CargoId == cargoId && x.LocationId == targetLocationId);
        Assert.Equal(4m, source.QuantityOnHand);
        Assert.Equal(0m, source.QuantityReserved);
        Assert.Equal(4m, source.QuantityAvailable);
        Assert.Equal(6m, destination.QuantityOnHand);
        Assert.Equal(0m, destination.QuantityReserved);
        Assert.Equal(6m, destination.QuantityAvailable);
        Assert.Equal(1, await verify.InventoryMovements.CountAsync(
            x => x.CargoId == cargoId && x.MovementType == "TRANSFER"));
    }


    [Fact]
    public async Task ConcurrentInboundPutawaysCannotReceiveMoreThanPhysicallyInspectedQuantity()
    {
        var connectionString = Environment.GetEnvironmentVariable("SMARTCFS_MYSQL_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var warehouseId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var shipmentId = Guid.NewGuid();
        var containerId = Guid.NewGuid();
        var cargoId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var receiptId = Guid.NewGuid();
        var inspectionId = Guid.NewGuid();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(connectionString!)
            .Options;
        await using (var seed = new AppDbContext(options))
        {
            await seed.Database.MigrateAsync();
            seed.AddRange(
                new UI.SmartCFS.Domain.Entities.MasterData.Warehouse
                {
                    Id = warehouseId, WarehouseCode = $"MYSQL-IN-WH-{warehouseId:N}",
                    WarehouseName = "Concurrent inbound warehouse", TotalArea = 100, IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.MasterData.Customer
                {
                    Id = customerId, CustomerCode = $"MYSQL-IN-CU-{customerId:N}",
                    CompanyName = "Concurrent inbound customer", IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.Inbound.Shipment
                {
                    Id = shipmentId, ShipmentCode = $"MYSQL-IN-SH-{shipmentId:N}",
                    CustomerId = customerId, CargoType = "LCL", Status = "Expected"
                },
                new UI.SmartCFS.Domain.Entities.Inbound.Container
                {
                    Id = containerId, ContainerNumber = $"MYSQL-IN-CO-{containerId:N}",
                    ContainerType = "20GP"
                },
                new UI.SmartCFS.Domain.Entities.Inbound.Cargo
                {
                    Id = cargoId, CargoCode = $"MYSQL-IN-CA-{cargoId:N}",
                    ShipmentId = shipmentId, CargoName = "Concurrent inbound cargo",
                    Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
                },
                new UI.SmartCFS.Domain.Entities.MasterData.WarehouseZone
                {
                    Id = zoneId, WarehouseId = warehouseId,
                    ZoneCode = $"MYSQL-IN-ZN-{zoneId:N}", ZoneName = "Concurrent inbound zone",
                    IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.MasterData.WarehouseLocation
                {
                    Id = locationId, ZoneId = zoneId,
                    LocationCode = $"MYSQL-IN-LO-{locationId:N}",
                    MaxWeight = 1000, MaxVolume = 1000, IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.Inbound.InboundReceipt
                {
                    Id = receiptId, ReceiptCode = $"MYSQL-IN-RC-{receiptId:N}",
                    ShipmentId = shipmentId, ContainerId = containerId,
                    ReceivedAt = DateTime.UtcNow, Status = "Pending"
                },
                new UI.SmartCFS.Domain.Entities.Inspection.CargoInspection
                {
                    Id = inspectionId, InspectionCode = $"MYSQL-IN-IP-{inspectionId:N}",
                    CargoId = cargoId, InboundReceiptId = receiptId,
                    InspectionType = "Inbound", ExpectedQuantity = 10, ActualQuantity = 10,
                    Condition = "Good", Status = "Completed", InspectedAt = DateTime.UtcNow
                });
            await seed.SaveChangesAsync();
        }

        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Exception?> TryPutawayAsync(string note)
        {
            await start.Task;
            try
            {
                await using var db = new AppDbContext(options);
                var service = new UI.SmartCFS.Infrastructure.Features.Inbound.InboundService(db);
                await service.PutawayReceiptAsync(
                    receiptId,
                    new UI.SmartCFS.Application.Features.Inbound.DTOs.PutawayInboundReceiptRequest(
                        new[]
                        {
                            new UI.SmartCFS.Application.Features.Inbound.DTOs.InboundPutawayLineRequest(
                                cargoId, locationId, 6, note)
                        }),
                    null, CancellationToken.None);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var first = TryPutawayAsync("Concurrent inbound batch one");
        var second = TryPutawayAsync("Concurrent inbound batch two");
        start.SetResult(true);
        var results = await Task.WhenAll(first, second);

        Assert.Single(results, x => x is null);
        var rejected = results.Single(x => x is not null)!;
        Assert.True(IsExpectedConcurrencyConflict(rejected),
            $"Unexpected concurrent inbound putaway failure: {rejected}");

        await using var verify = new AppDbContext(options);
        var balance = await verify.InventoryBalances.SingleAsync(
            x => x.CargoId == cargoId && x.LocationId == locationId);
        Assert.Equal(6m, balance.QuantityOnHand);
        Assert.Equal(0m, balance.QuantityReserved);
        Assert.Equal(1, await verify.InventoryMovements.CountAsync(
            x => x.CargoId == cargoId && x.MovementType == "IN" &&
                 x.ReferenceCode == $"MYSQL-IN-RC-{receiptId:N}"));
        Assert.Equal("Partial", (await verify.InboundReceipts.SingleAsync(x => x.Id == receiptId)).Status);
    }


    [Fact]
    public async Task ConcurrentCountApprovalsApplyStockAdjustmentExactlyOnce()
    {
        var connectionString = Environment.GetEnvironmentVariable("SMARTCFS_MYSQL_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var warehouseId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var shipmentId = Guid.NewGuid();
        var cargoId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var balanceId = Guid.NewGuid();
        var countId = Guid.NewGuid();
        var detailId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(connectionString!)
            .Options;

        await using (var seed = new AppDbContext(options))
        {
            await seed.Database.MigrateAsync();
            seed.AddRange(
                new UI.SmartCFS.Domain.Entities.MasterData.Warehouse
                {
                    Id = warehouseId, WarehouseCode = $"MYSQL-COUNT-WH-{warehouseId:N}",
                    WarehouseName = "Concurrent count warehouse", TotalArea = 100, IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.MasterData.Customer
                {
                    Id = customerId, CustomerCode = $"MYSQL-COUNT-CU-{customerId:N}",
                    CompanyName = "Concurrent count customer", IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.Inbound.Shipment
                {
                    Id = shipmentId, ShipmentCode = $"MYSQL-COUNT-SH-{shipmentId:N}",
                    CustomerId = customerId, CargoType = "LCL", Status = "Expected"
                },
                new UI.SmartCFS.Domain.Entities.Inbound.Cargo
                {
                    Id = cargoId, CargoCode = $"MYSQL-COUNT-CA-{cargoId:N}",
                    ShipmentId = shipmentId, CargoName = "Concurrent count cargo",
                    Quantity = 10, Unit = "PCS"
                },
                new UI.SmartCFS.Domain.Entities.MasterData.WarehouseZone
                {
                    Id = zoneId, WarehouseId = warehouseId,
                    ZoneCode = $"MYSQL-COUNT-ZN-{zoneId:N}", ZoneName = "Concurrent count zone",
                    IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.MasterData.WarehouseLocation
                {
                    Id = locationId, ZoneId = zoneId,
                    LocationCode = $"MYSQL-COUNT-LO-{locationId:N}", IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.Inventory.InventoryBalance
                {
                    Id = balanceId, CargoId = cargoId, LocationId = locationId,
                    QuantityOnHand = 5, QuantityReserved = 0, Status = "Available"
                },
                new UI.SmartCFS.Domain.Entities.Inventory.InventoryCount
                {
                    Id = countId, CountCode = $"MYSQL-COUNT-{countId:N}",
                    WarehouseId = warehouseId, LocationId = locationId,
                    CountDate = DateTime.UtcNow, Status = "Pending"
                },
                new UI.SmartCFS.Domain.Entities.Inventory.InventoryCountDetail
                {
                    Id = detailId, InventoryCountId = countId, CargoId = cargoId,
                    LocationId = locationId, SystemQuantity = 5, ActualQuantity = 8,
                    Notes = "Concurrent approval regression"
                });
            await seed.SaveChangesAsync();
        }

        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Exception?> TryApproveAsync()
        {
            await start.Task;
            try
            {
                await using var db = new AppDbContext(options);
                var service = new InventoryCountService(db);
                await service.ApproveCountAsync(countId, null, CancellationToken.None);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var first = TryApproveAsync();
        var second = TryApproveAsync();
        start.SetResult(true);
        var results = await Task.WhenAll(first, second);

        Assert.Single(results, x => x is null);
        var rejected = results.Single(x => x is not null)!;
        Assert.True(IsExpectedConcurrencyConflict(rejected),
            $"Unexpected concurrent count approval failure: {rejected}");

        await using var verify = new AppDbContext(options);
        var balance = await verify.InventoryBalances.SingleAsync(x => x.Id == balanceId);
        Assert.Equal(8m, balance.QuantityOnHand);
        Assert.Equal(0m, balance.QuantityReserved);
        Assert.Equal("Approved", (await verify.InventoryCounts.SingleAsync(x => x.Id == countId)).Status);
        var adjustment = await verify.InventoryMovements
            .Where(x => x.ReferenceCode == $"MYSQL-COUNT-{countId:N}" && x.MovementType == "ADJUSTMENT")
            .ToListAsync();
        var movement = Assert.Single(adjustment);
        Assert.Equal(3m, movement.Quantity);
    }


    [Fact]
    public async Task ConcurrentOutboundReleaseDeductsStockAndWritesOutboundMovementExactlyOnce()
    {
        var connectionString = Environment.GetEnvironmentVariable("SMARTCFS_MYSQL_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var warehouseId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var shipmentId = Guid.NewGuid();
        var cargoId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var detailId = Guid.NewGuid();
        var balanceId = Guid.NewGuid();
        var pickingTaskId = Guid.NewGuid();
        var inspectionId = Guid.NewGuid();
        var releaseCheckId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(connectionString!)
            .Options;

        await using (var seed = new AppDbContext(options))
        {
            await seed.Database.MigrateAsync();
            seed.AddRange(
                new UI.SmartCFS.Domain.Entities.MasterData.Warehouse
                {
                    Id = warehouseId, WarehouseCode = $"MYSQL-OUT-WH-{warehouseId:N}",
                    WarehouseName = "Concurrent outbound warehouse", TotalArea = 100, IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.MasterData.Customer
                {
                    Id = customerId, CustomerCode = $"MYSQL-OUT-CU-{customerId:N}",
                    CompanyName = "Concurrent outbound customer", IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.Inbound.Shipment
                {
                    Id = shipmentId, ShipmentCode = $"MYSQL-OUT-SH-{shipmentId:N}",
                    CustomerId = customerId, CargoType = "LCL", Status = "Expected"
                },
                new UI.SmartCFS.Domain.Entities.Inbound.Cargo
                {
                    Id = cargoId, CargoCode = $"MYSQL-OUT-CA-{cargoId:N}",
                    ShipmentId = shipmentId, CargoName = "Concurrent outbound cargo",
                    Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
                },
                new UI.SmartCFS.Domain.Entities.MasterData.WarehouseZone
                {
                    Id = zoneId, WarehouseId = warehouseId,
                    ZoneCode = $"MYSQL-OUT-ZN-{zoneId:N}", ZoneName = "Concurrent outbound zone",
                    IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.MasterData.WarehouseLocation
                {
                    Id = locationId, ZoneId = zoneId,
                    LocationCode = $"MYSQL-OUT-LO-{locationId:N}",
                    MaxWeight = 1000, MaxVolume = 1000, IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.Outbound.OutboundOrder
                {
                    Id = orderId, OrderCode = $"MYSQL-OUT-ORDER-{orderId:N}",
                    CustomerId = customerId, RequestedDate = DateTime.UtcNow, Status = "ReadyForRelease"
                },
                new UI.SmartCFS.Domain.Entities.Outbound.OutboundOrderDetail
                {
                    Id = detailId, OutboundOrderId = orderId, CargoId = cargoId,
                    RequestedQuantity = 10, ApprovedQuantity = 10, ReleasedQuantity = 0, Unit = "PCS"
                },
                new UI.SmartCFS.Domain.Entities.Inventory.InventoryBalance
                {
                    Id = balanceId, CargoId = cargoId, LocationId = locationId,
                    QuantityOnHand = 10, QuantityReserved = 10, Status = "Available"
                },
                new UI.SmartCFS.Domain.Entities.Outbound.PickingTask
                {
                    Id = pickingTaskId, TaskCode = $"MYSQL-OUT-PICK-{pickingTaskId:N}",
                    OutboundOrderId = orderId, CargoId = cargoId, LocationId = locationId,
                    RequestedQuantity = 10, PickedQuantity = 10, Status = "Completed",
                    CompletedAt = DateTime.UtcNow
                },
                new UI.SmartCFS.Domain.Entities.Outbound.OutboundInspection
                {
                    Id = inspectionId, InspectionCode = $"MYSQL-OUT-INSP-{inspectionId:N}",
                    OutboundOrderId = orderId, CargoId = cargoId,
                    ExpectedQuantity = 10, ActualQuantity = 10, Condition = "Good",
                    IsPassed = true, Status = "Completed", InspectedAt = DateTime.UtcNow
                },
                new UI.SmartCFS.Domain.Entities.Outbound.CargoReleaseCheck
                {
                    Id = releaseCheckId, CheckCode = $"MYSQL-OUT-REL-{releaseCheckId:N}",
                    OutboundOrderId = orderId, CargoId = cargoId,
                    CustomsCleared = true, DocumentsVerified = true,
                    PaymentCompleted = true, CargoNotOnHold = true,
                    Status = "Passed", CheckedAt = DateTime.UtcNow
                });
            await seed.SaveChangesAsync();
        }

        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Exception?> TryReleaseAsync()
        {
            await start.Task;
            try
            {
                await using var db = new AppDbContext(options);
                var service = new OutboundService(db);
                await service.UpdateOrderStatusAsync(orderId, "Released", null, CancellationToken.None);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var first = TryReleaseAsync();
        var second = TryReleaseAsync();
        start.SetResult(true);
        var results = await Task.WhenAll(first, second);

        Assert.Single(results, x => x is null);
        var rejected = results.Single(x => x is not null)!;
        Assert.True(IsExpectedConcurrencyConflict(rejected),
            $"Unexpected concurrent outbound release failure: {rejected}");

        await using var verify = new AppDbContext(options);
        var balance = await verify.InventoryBalances.SingleAsync(x => x.Id == balanceId);
        Assert.Equal(0m, balance.QuantityOnHand);
        Assert.Equal(0m, balance.QuantityReserved);
        var order = await verify.OutboundOrders.SingleAsync(x => x.Id == orderId);
        Assert.Equal("Released", order.Status);
        Assert.NotNull(order.ActualReleaseDate);
        Assert.Equal(10m, (await verify.OutboundOrderDetails.SingleAsync(x => x.Id == detailId)).ReleasedQuantity);
        var movement = await verify.InventoryMovements
            .Where(x => x.CargoId == cargoId && x.MovementType == "OUT" && x.ReferenceCode == order.OrderCode)
            .ToListAsync();
        var outboundMovement = Assert.Single(movement);
        Assert.Equal(10m, outboundMovement.Quantity);
    }


    [Fact]
    public async Task ConcurrentHandoverCreationProducesOnlyOneRecordForReleasedOrder()
    {
        var connectionString = Environment.GetEnvironmentVariable("SMARTCFS_MYSQL_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(connectionString!)
            .Options;

        await using (var seed = new AppDbContext(options))
        {
            await seed.Database.MigrateAsync();
            seed.AddRange(
                new UI.SmartCFS.Domain.Entities.MasterData.Customer
                {
                    Id = customerId, CustomerCode = $"MYSQL-HO-CU-{customerId:N}",
                    CompanyName = "Concurrent handover customer", IsActive = true
                },
                new UI.SmartCFS.Domain.Entities.Outbound.OutboundOrder
                {
                    Id = orderId, OrderCode = $"MYSQL-HO-ORDER-{orderId:N}",
                    CustomerId = customerId, RequestedDate = DateTime.UtcNow, Status = "Released"
                });
            await seed.SaveChangesAsync();
        }

        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Exception?> TryCreateHandoverAsync(string code)
        {
            await start.Task;
            try
            {
                await using var db = new AppDbContext(options);
                var service = new OutboundService(db);
                await service.CreateHandoverAsync(
                    new CreateCargoHandoverRequest(code, orderId, "Receiver", "0900000000",
                        "51A-12345", "Driver", null, null),
                    null, CancellationToken.None);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var first = TryCreateHandoverAsync($"MYSQL-HO-{Guid.NewGuid():N}");
        var second = TryCreateHandoverAsync($"MYSQL-HO-{Guid.NewGuid():N}");
        start.SetResult(true);
        var results = await Task.WhenAll(first, second);

        Assert.Single(results, x => x is null);
        var rejected = results.Single(x => x is not null)!;
        Assert.True(IsExpectedConcurrencyConflict(rejected),
            $"Unexpected concurrent handover failure: {rejected}");

        await using var verify = new AppDbContext(options);
        var handovers = await verify.CargoHandovers
            .Where(x => x.OutboundOrderId == orderId)
            .ToListAsync();
        Assert.Single(handovers);
    }

    private static bool IsExpectedConcurrencyConflict(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is InvalidOperationException)
                return true;
            if (current is MySqlException { Number: 1062 or 1205 or 1213 })
                return true;
        }

        return false;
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