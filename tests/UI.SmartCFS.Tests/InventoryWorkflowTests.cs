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