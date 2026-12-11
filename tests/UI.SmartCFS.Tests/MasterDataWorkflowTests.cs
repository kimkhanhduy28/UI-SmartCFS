using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.MasterData.DTOs;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Infrastructure.Features.MasterData;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class MasterDataWorkflowTests
{
    [Fact]
    public async Task CannotCreateZoneUnderInactiveWarehouse()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var warehouse = new Warehouse
        {
            WarehouseCode = "WH-OFF",
            WarehouseName = "Inactive warehouse",
            IsActive = false
        };
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var service = new MasterDataService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateWarehouseZoneAsync(
                new CreateWarehouseZoneRequest(warehouse.Id, "Z1", "Zone 1", null),
                CancellationToken.None));
    }

    [Fact]
    public async Task CannotCreateLocationUnderInactiveZone()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var warehouse = new Warehouse { WarehouseCode = "WH-ON", WarehouseName = "Active warehouse" };
        var zone = new WarehouseZone
        {
            WarehouseId = warehouse.Id,
            ZoneCode = "Z-OFF",
            ZoneName = "Inactive zone",
            IsActive = false
        };
        db.AddRange(warehouse, zone);
        await db.SaveChangesAsync();

        var service = new MasterDataService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateWarehouseLocationAsync(
                new CreateWarehouseLocationRequest(zone.Id, "A-01", null, 100, 100),
                CancellationToken.None));
    }

    [Fact]
    public async Task CannotMoveLocationToAnotherZoneWhenItContainsStock()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var firstWarehouse = new Warehouse { WarehouseCode = "WH-1", WarehouseName = "Warehouse 1" };
        var secondWarehouse = new Warehouse { WarehouseCode = "WH-2", WarehouseName = "Warehouse 2" };
        var firstZone = new WarehouseZone { WarehouseId = firstWarehouse.Id, ZoneCode = "Z1", ZoneName = "Zone 1" };
        var secondZone = new WarehouseZone { WarehouseId = secondWarehouse.Id, ZoneCode = "Z2", ZoneName = "Zone 2" };
        var location = new WarehouseLocation { ZoneId = firstZone.Id, LocationCode = "A-01", MaxWeight = 100, MaxVolume = 100 };
        var shipment = new Shipment { ShipmentCode = "SHIP-MD-001", CargoType = "LCL" };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-MD-001", ShipmentId = shipment.Id, CargoName = "Stored cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        var balance = new InventoryBalance
        {
            CargoId = cargo.Id, LocationId = location.Id, QuantityOnHand = 4, QuantityReserved = 1
        };
        db.AddRange(firstWarehouse, secondWarehouse, firstZone, secondZone, location, shipment, cargo, balance);
        await db.SaveChangesAsync();

        var service = new MasterDataService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateWarehouseLocationAsync(
                location.Id,
                new UpdateWarehouseLocationRequest(secondZone.Id, "A-01", null, 100, 100, true),
                CancellationToken.None));

        Assert.Equal(firstZone.Id, (await db.WarehouseLocations.SingleAsync(x => x.Id == location.Id)).ZoneId);
        Assert.Equal(4m, (await db.InventoryBalances.SingleAsync(x => x.Id == balance.Id)).QuantityOnHand);
    }

    [Fact]
    public async Task CannotDeleteCustomerReferencedByInboundShipment()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer
        {
            CustomerCode = "CUS-SHIP-001",
            CompanyName = "Shipment customer"
        };
        db.Customers.Add(customer);
        db.Shipments.Add(new Shipment
        {
            ShipmentCode = "SHIP-CUS-001",
            CustomerId = customer.Id,
            CargoType = "LCL"
        });
        await db.SaveChangesAsync();

        var service = new MasterDataService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DeleteCustomerAsync(customer.Id, CancellationToken.None));

        Assert.True(await db.Customers.AnyAsync(x => x.Id == customer.Id));
    }

}