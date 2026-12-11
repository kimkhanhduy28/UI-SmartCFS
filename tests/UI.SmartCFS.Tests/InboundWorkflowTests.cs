using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Inbound.DTOs;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Infrastructure.Features.Inbound;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class InboundWorkflowTests
{
    [Fact]
    public async Task CannotCreateCargoForShipmentOwnedByInactiveCustomer()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer
        {
            CustomerCode = "CUS-OFF",
            CompanyName = "Inactive customer",
            IsActive = false
        };
        var shipment = new Shipment
        {
            ShipmentCode = "SHIP-OFF",
            CustomerId = customer.Id,
            CargoType = "LCL"
        };
        db.AddRange(customer, shipment);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateCargoAsync(
                new CreateCargoRequest("CARGO-OFF", shipment.Id, "Cargo", null, null, 10, "PCS", 10, 1),
                CancellationToken.None));
    }

    [Fact]
    public async Task CannotChangeShipmentCustomerAfterCargoHasBeenRegistered()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var currentCustomer = new Customer { CustomerCode = "CUS-1", CompanyName = "Current customer" };
        var nextCustomer = new Customer { CustomerCode = "CUS-2", CompanyName = "Next customer" };
        var shipment = new Shipment
        {
            ShipmentCode = "SHIP-OWN",
            CustomerId = currentCustomer.Id,
            CargoType = "LCL",
            Status = "Expected"
        };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-OWN",
            ShipmentId = shipment.Id,
            CargoName = "Registered cargo",
            Quantity = 5,
            Unit = "PCS"
        };
        db.AddRange(currentCustomer, nextCustomer, shipment, cargo);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateShipmentAsync(
                shipment.Id,
                new UpdateShipmentRequest(
                    shipment.ShipmentCode, nextCustomer.Id, shipment.Description,
                    shipment.CargoType, shipment.Status, shipment.ExpectedArrival, shipment.ActualArrival),
                CancellationToken.None));

        Assert.Equal(currentCustomer.Id,
            (await db.Shipments.SingleAsync(x => x.Id == shipment.Id)).CustomerId);
    }
}