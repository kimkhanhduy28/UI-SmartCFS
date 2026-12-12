using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Infrastructure.Features.Inventory;
using UI.SmartCFS.Infrastructure.Persistence;
using UI.SmartCFS.Application.Features.Inventory.DTOs;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class InventoryWorkflowTests
{
    [Fact]
    public async Task CancellingPendingCountReleasesLocationForStockMovement()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var count = new InventoryCount
        {
            CountCode = "COUNT-CANCEL-001",
            WarehouseId = warehouse.Id,
            LocationId = location.Id,
            CountDate = DateTime.UtcNow,
            Status = "Pending"
        };
        db.AddRange(warehouse, zone, location, shipment, cargo, count);
        db.InventoryCountDetails.Add(new InventoryCountDetail
        {
            InventoryCountId = count.Id,
            CargoId = cargo.Id,
            LocationId = location.Id,
            SystemQuantity = 0,
            ActualQuantity = 0
        });
        await db.SaveChangesAsync();

        var inventory = new InventoryService(db);
        var movementRequest = new CreateInventoryMovementRequest(
            cargo.Id, null, location.Id, "IN", 2m, "TEST-IN-001", "test movement");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            inventory.CreateMovementAsync(movementRequest, null, CancellationToken.None));

        var counts = new InventoryCountService(db);
        var cancelled = await counts.CancelCountAsync(count.Id, null, CancellationToken.None);

        Assert.NotNull(cancelled);
        Assert.Equal("Cancelled", cancelled.Status);

        var movement = await inventory.CreateMovementAsync(
            movementRequest, null, CancellationToken.None);

        Assert.Equal("IN", movement.MovementType);
        Assert.Equal(2m, movement.Quantity);
        Assert.Equal(2m, await db.InventoryBalances
            .Where(x => x.CargoId == cargo.Id && x.LocationId == location.Id)
            .Select(x => x.QuantityOnHand).SingleAsync());
    }

    [Fact]
    public async Task CountListingGroupsDetailsUnderTheirOwnHeader()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var first = new InventoryCount { CountCode = "COUNT-LIST-001", WarehouseId = warehouse.Id, CountDate = DateTime.UtcNow, Status = "Pending" };
        var second = new InventoryCount { CountCode = "COUNT-LIST-002", WarehouseId = warehouse.Id, CountDate = DateTime.UtcNow.AddMinutes(-1), Status = "Pending" };
        db.AddRange(warehouse, zone, location, shipment, cargo, first, second);
        db.InventoryCountDetails.AddRange(
            new InventoryCountDetail { InventoryCountId = first.Id, CargoId = cargo.Id, LocationId = location.Id, SystemQuantity = 5, ActualQuantity = 4 },
            new InventoryCountDetail { InventoryCountId = second.Id, CargoId = cargo.Id, LocationId = location.Id, SystemQuantity = 3, ActualQuantity = 3 });
        await db.SaveChangesAsync();

        var service = new InventoryCountService(db);
        var result = await service.GetCountsAsync(null, CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Single(result.Single(x => x.Id == first.Id).Lines);
        Assert.Single(result.Single(x => x.Id == second.Id).Lines);
        Assert.Equal(5m, result.Single(x => x.Id == first.Id).Lines[0].SystemQuantity);
        Assert.Equal(-1m, result.Single(x => x.Id == first.Id).Lines[0].Difference);
        Assert.Equal(0m, result.Single(x => x.Id == second.Id).Lines[0].Difference);
    }

    [Fact]
    public async Task CountApprovalCannotReduceStockBelowReservedQuantity()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var count = new InventoryCount { CountCode = "COUNT-RESERVED-001", WarehouseId = warehouse.Id, CountDate = DateTime.UtcNow, Status = "Pending" };
        var balance = new InventoryBalance { CargoId = cargo.Id, LocationId = location.Id, QuantityOnHand = 5, QuantityReserved = 3 };
        db.AddRange(warehouse, zone, location, shipment, cargo, count, balance);
        db.InventoryCountDetails.Add(new InventoryCountDetail
        {
            InventoryCountId = count.Id, CargoId = cargo.Id, LocationId = location.Id,
            SystemQuantity = 5, ActualQuantity = 2
        });
        await db.SaveChangesAsync();

        var service = new InventoryCountService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApproveCountAsync(count.Id, null, CancellationToken.None));

        Assert.Equal("Pending", (await db.InventoryCounts.SingleAsync(x => x.Id == count.Id)).Status);
        Assert.Equal(5m, (await db.InventoryBalances.SingleAsync(x => x.Id == balance.Id)).QuantityOnHand);
        Assert.Equal(3m, (await db.InventoryBalances.SingleAsync(x => x.Id == balance.Id)).QuantityReserved);
    }


    [Fact]
    public async Task CountApprovalWritesVarianceAndOperatorNotesToAdjustmentLedger()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var count = new InventoryCount
        {
            CountCode = "COUNT-AUDIT-001", WarehouseId = warehouse.Id,
            CountDate = DateTime.UtcNow, Status = "Pending"
        };
        var balance = new InventoryBalance
        {
            CargoId = cargo.Id, LocationId = location.Id,
            QuantityOnHand = 8, QuantityReserved = 2, Status = "Available"
        };
        db.AddRange(warehouse, zone, location, shipment, cargo, count, balance);
        db.InventoryCountDetails.Add(new InventoryCountDetail
        {
            InventoryCountId = count.Id, CargoId = cargo.Id, LocationId = location.Id,
            SystemQuantity = 8, ActualQuantity = 5, Notes = "Thiếu 3 kiện khi kiểm đếm"
        });
        await db.SaveChangesAsync();

        var service = new InventoryCountService(db);
        var approved = await service.ApproveCountAsync(count.Id, null, CancellationToken.None);

        Assert.NotNull(approved);
        Assert.Equal("Approved", approved.Status);
        var movement = await db.InventoryMovements.SingleAsync();
        Assert.Equal("ADJUSTMENT", movement.MovementType);
        Assert.Equal(3m, movement.Quantity);
        Assert.Equal(location.Id, movement.FromLocationId);
        Assert.Null(movement.ToLocationId);
        Assert.Equal("COUNT-AUDIT-001", movement.ReferenceCode);
        Assert.Contains("Thiếu 3 kiện khi kiểm đếm", movement.Notes);
        var updated = await db.InventoryBalances.SingleAsync();
        Assert.Equal(5m, updated.QuantityOnHand);
        Assert.Equal(2m, updated.QuantityReserved);
    }


    [Fact]
    public async Task TransferMovesOnlyAvailableQuantityAndWritesSingleLedgerEntry()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, sourceLocation, shipment, cargo) = CreateWarehouseCargo();
        var destinationLocation = new WarehouseLocation
        {
            ZoneId = zone.Id, LocationCode = "A-02", MaxWeight = 100, MaxVolume = 100
        };
        var sourceBalance = new InventoryBalance
        {
            CargoId = cargo.Id, LocationId = sourceLocation.Id,
            QuantityOnHand = 10, QuantityReserved = 2, Status = "Available"
        };
        db.AddRange(warehouse, zone, sourceLocation, destinationLocation, shipment, cargo, sourceBalance);
        await db.SaveChangesAsync();

        var service = new InventoryService(db);
        var movement = await service.CreateMovementAsync(
            new CreateInventoryMovementRequest(cargo.Id, sourceLocation.Id, destinationLocation.Id,
                "TRANSFER", 3, "TRANSFER-001", "Relocate stock"),
            null, CancellationToken.None);

        Assert.Equal("TRANSFER", movement.MovementType);
        Assert.Equal(sourceLocation.Id, movement.FromLocationId);
        Assert.Equal(destinationLocation.Id, movement.ToLocationId);
        Assert.Equal(3m, movement.Quantity);

        var source = await db.InventoryBalances.SingleAsync(x => x.LocationId == sourceLocation.Id);
        var destination = await db.InventoryBalances.SingleAsync(x => x.LocationId == destinationLocation.Id);
        Assert.Equal(7m, source.QuantityOnHand);
        Assert.Equal(2m, source.QuantityReserved);
        Assert.Equal(5m, source.QuantityAvailable);
        Assert.Equal(3m, destination.QuantityOnHand);
        Assert.Equal(3m, destination.QuantityAvailable);
        Assert.Single(await db.InventoryMovements.ToListAsync());
    }

    [Fact]
    public async Task OutboundMovementCannotConsumeReservedStock()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var balance = new InventoryBalance
        {
            CargoId = cargo.Id, LocationId = location.Id,
            QuantityOnHand = 5, QuantityReserved = 4, Status = "Available"
        };
        db.AddRange(warehouse, zone, location, shipment, cargo, balance);
        await db.SaveChangesAsync();

        var service = new InventoryService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateMovementAsync(
                new CreateInventoryMovementRequest(cargo.Id, location.Id, null,
                    "OUT", 2, "OUT-RESERVED-001", null),
                null, CancellationToken.None));

        var unchanged = await db.InventoryBalances.SingleAsync();
        Assert.Equal(5m, unchanged.QuantityOnHand);
        Assert.Equal(4m, unchanged.QuantityReserved);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }

    [Fact]
    public async Task MovementHistoryCanBeFilteredByTypeLocationDateAndReference()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var otherLocation = new WarehouseLocation
        {
            ZoneId = zone.Id, LocationCode = "A-02", MaxWeight = 100, MaxVolume = 100
        };
        var now = DateTime.UtcNow;
        var matching = new InventoryMovement
        {
            CargoId = cargo.Id, FromLocationId = location.Id, ToLocationId = otherLocation.Id,
            MovementType = "TRANSFER", Quantity = 2, ReferenceCode = "MOVE-TRACE-2026",
            MovementDate = now.AddHours(-2)
        };
        var wrongType = new InventoryMovement
        {
            CargoId = cargo.Id, ToLocationId = location.Id, MovementType = "IN",
            Quantity = 3, ReferenceCode = "RECEIPT-TRACE-2026", MovementDate = now.AddHours(-1)
        };
        var wrongReference = new InventoryMovement
        {
            CargoId = cargo.Id, FromLocationId = otherLocation.Id, ToLocationId = location.Id,
            MovementType = "TRANSFER", Quantity = 1, ReferenceCode = "MOVE-OTHER",
            MovementDate = now.AddDays(-3)
        };
        db.AddRange(warehouse, zone, location, otherLocation, shipment, cargo,
            matching, wrongType, wrongReference);
        await db.SaveChangesAsync();

        var service = new InventoryService(db);
        var result = await service.GetMovementsAsync(
            cargo.Id, now.AddDays(-1), now, CancellationToken.None,
            " transfer ", location.Id, "TRACE-2026");

        var movement = Assert.Single(result);
        Assert.Equal(matching.Id, movement.Id);
        Assert.Equal("TRANSFER", movement.MovementType);
        Assert.Equal("MOVE-TRACE-2026", movement.ReferenceCode);
    }

    [Fact]
    public async Task MovementHistoryRejectsUnknownMovementTypeFilter()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var service = new InventoryService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.GetMovementsAsync(null, null, null, CancellationToken.None, "UNKNOWN"));
    }

    [Fact]
    public async Task InventoryCountCodeAndCargoLocationLinesAreUnique()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var first = new InventoryCount
        {
            CountCode = "COUNT-UNIQUE-001", WarehouseId = warehouse.Id,
            CountDate = DateTime.UtcNow, Status = "Pending"
        };
        db.AddRange(warehouse, zone, location, shipment, cargo, first);
        await db.SaveChangesAsync();

        var duplicateCode = new InventoryCount
        {
            CountCode = first.CountCode, WarehouseId = warehouse.Id,
            CountDate = DateTime.UtcNow, Status = "Pending"
        };
        db.InventoryCounts.Add(duplicateCode);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.Entry(duplicateCode).State = EntityState.Detached;

        var firstLine = new InventoryCountDetail
        {
            InventoryCountId = first.Id, CargoId = cargo.Id, LocationId = location.Id,
            SystemQuantity = 0, ActualQuantity = 1
        };
        db.InventoryCountDetails.Add(firstLine);
        await db.SaveChangesAsync();

        db.InventoryCountDetails.Add(new InventoryCountDetail
        {
            InventoryCountId = first.Id, CargoId = cargo.Id, LocationId = location.Id,
            SystemQuantity = 0, ActualQuantity = 2
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task CountApprovalRejectsPreExistingInvalidReservationInvariant()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var count = new InventoryCount
        {
            CountCode = "COUNT-CORRUPT-001", WarehouseId = warehouse.Id,
            CountDate = DateTime.UtcNow, Status = "Pending"
        };
        var balance = new InventoryBalance
        {
            CargoId = cargo.Id, LocationId = location.Id,
            QuantityOnHand = 5, QuantityReserved = 6, Status = "Available"
        };
        db.AddRange(warehouse, zone, location, shipment, cargo, count, balance);
        db.InventoryCountDetails.Add(new InventoryCountDetail
        {
            InventoryCountId = count.Id, CargoId = cargo.Id, LocationId = location.Id,
            SystemQuantity = 5, ActualQuantity = 8
        });
        await db.SaveChangesAsync();

        var service = new InventoryCountService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApproveCountAsync(count.Id, null, CancellationToken.None));

        Assert.Equal("Pending", (await db.InventoryCounts.SingleAsync()).Status);
        var unchanged = await db.InventoryBalances.SingleAsync();
        Assert.Equal(5m, unchanged.QuantityOnHand);
        Assert.Equal(6m, unchanged.QuantityReserved);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }

    [Fact]
    public async Task InboundMovementCannotSilentlyModifyInvalidDestinationBalance()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, cargo) = CreateWarehouseCargo();
        var balance = new InventoryBalance
        {
            CargoId = cargo.Id, LocationId = location.Id,
            QuantityOnHand = 5, QuantityReserved = 6, Status = "Available"
        };
        db.AddRange(warehouse, zone, location, shipment, cargo, balance);
        await db.SaveChangesAsync();

        var service = new InventoryService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateMovementAsync(
                new CreateInventoryMovementRequest(cargo.Id, null, location.Id,
                    "IN", 2, "IN-CORRUPT-001", null),
                null, CancellationToken.None));

        var unchanged = await db.InventoryBalances.SingleAsync();
        Assert.Equal(5m, unchanged.QuantityOnHand);
        Assert.Equal(6m, unchanged.QuantityReserved);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }

    [Fact]
    public async Task CountApprovalRollsBackEarlierAdjustmentsWhenLaterLineIsInvalid()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (warehouse, zone, location, shipment, firstCargo) = CreateWarehouseCargo();
        var secondCargo = new Cargo
        {
            CargoCode = "CARGO-COUNT-ATOMIC-2", ShipmentId = shipment.Id,
            CargoName = "Second cargo", Quantity = 10, Unit = "PCS"
        };
        var count = new InventoryCount
        {
            CountCode = "COUNT-ATOMIC-001", WarehouseId = warehouse.Id,
            CountDate = DateTime.UtcNow, Status = "Pending"
        };
        var firstBalance = new InventoryBalance
        {
            CargoId = firstCargo.Id, LocationId = location.Id,
            QuantityOnHand = 5, QuantityReserved = 1, Status = "Available"
        };
        var secondBalance = new InventoryBalance
        {
            CargoId = secondCargo.Id, LocationId = location.Id,
            QuantityOnHand = 5, QuantityReserved = 4, Status = "Available"
        };
        db.AddRange(warehouse, zone, location, shipment, firstCargo, secondCargo,
            count, firstBalance, secondBalance);
        db.InventoryCountDetails.AddRange(
            new InventoryCountDetail
            {
                InventoryCountId = count.Id, CargoId = firstCargo.Id, LocationId = location.Id,
                SystemQuantity = 5, ActualQuantity = 4
            },
            new InventoryCountDetail
            {
                InventoryCountId = count.Id, CargoId = secondCargo.Id, LocationId = location.Id,
                SystemQuantity = 5, ActualQuantity = 3
            });
        await db.SaveChangesAsync();

        var service = new InventoryCountService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApproveCountAsync(count.Id, null, CancellationToken.None));

        await db.Entry(count).ReloadAsync();
        await db.Entry(firstBalance).ReloadAsync();
        await db.Entry(secondBalance).ReloadAsync();
        Assert.Equal("Pending", count.Status);
        Assert.Equal(5m, firstBalance.QuantityOnHand);
        Assert.Equal(1m, firstBalance.QuantityReserved);
        Assert.Equal(5m, secondBalance.QuantityOnHand);
        Assert.Equal(4m, secondBalance.QuantityReserved);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }

    private static (Warehouse Warehouse, WarehouseZone Zone, WarehouseLocation Location, Shipment Shipment, Cargo Cargo)
        CreateWarehouseCargo()
    {
        var warehouse = new Warehouse { WarehouseCode = "WH-TEST", WarehouseName = "Test Warehouse" };
        var zone = new WarehouseZone { WarehouseId = warehouse.Id, ZoneCode = "A", ZoneName = "Zone A" };
        var location = new WarehouseLocation { ZoneId = zone.Id, LocationCode = "A-01", MaxWeight = 100, MaxVolume = 100 };
        var shipment = new Shipment { ShipmentCode = "SHIP-TEST", CargoType = "LCL" };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-TEST", ShipmentId = shipment.Id, CargoName = "Test cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        return (warehouse, zone, location, shipment, cargo);
    }
}