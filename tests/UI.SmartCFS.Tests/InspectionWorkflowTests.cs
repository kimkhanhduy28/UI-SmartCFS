using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Inspection.DTOs;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.Inspection;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Infrastructure.Features.Inspection;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class InspectionWorkflowTests
{
    [Fact]
    public async Task HoldMustBeUniqueActiveAndCanBeReleasedWithAuditDetails()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-HOLD", CompanyName = "Hold customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-HOLD", CustomerId = customer.Id, CargoType = "LCL" };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-HOLD", ShipmentId = shipment.Id, CargoName = "Held cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        db.AddRange(customer, shipment, cargo);
        await db.SaveChangesAsync();

        var service = new InspectionService(db);
        var hold = await service.CreateHoldAsync(
            new CreateCargoHoldRequest("HOLD-001", cargo.Id, null, "Inspection discrepancy", null),
            null, CancellationToken.None);

        Assert.Equal("Active", hold.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateHoldAsync(
                new CreateCargoHoldRequest("HOLD-002", cargo.Id, null, "Duplicate active hold", null),
                null, CancellationToken.None));

        var released = await service.ReleaseHoldAsync(
            hold.Id, new ReleaseCargoHoldRequest("Inspection completed and approved"),
            null, CancellationToken.None);

        Assert.NotNull(released);
        Assert.Equal("Released", released.Status);
        Assert.Equal("Inspection completed and approved", released.ReleaseNotes);
        Assert.NotNull(released.ReleasedAt);

        var secondHold = await service.CreateHoldAsync(
            new CreateCargoHoldRequest("HOLD-003", cargo.Id, null, "New issue after release", null),
            null, CancellationToken.None);
        Assert.Equal("Active", secondHold.Status);
        Assert.Equal(1, (await service.GetHoldsAsync(cargo.Id, true, CancellationToken.None)).Count);
    }

    [Fact]
    public async Task DiscrepancyMustBelongToInspectionCargoAndCannotBeResolvedTwice()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-DISC", CompanyName = "Discrepancy customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-DISC", CustomerId = customer.Id, CargoType = "LCL" };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-DISC", ShipmentId = shipment.Id, CargoName = "Discrepant cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        db.AddRange(customer, shipment, cargo);
        await db.SaveChangesAsync();

        var service = new InspectionService(db);
        var inspection = await service.CreateInspectionAsync(
            new CreateCargoInspectionRequest("INSP-DISC-001", cargo.Id, null, "Inbound",
                10, 8, "Damaged", true, "Two units missing", null), null, CancellationToken.None);

        var discrepancy = await service.CreateDiscrepancyAsync(
            new CreateCargoDiscrepancyRequest("DISC-001", inspection.Id, "Quantity",
                10, 8, "Two units missing during receiving", "High"),
            null, CancellationToken.None);

        Assert.Equal(cargo.Id, discrepancy.CargoId);
        Assert.Equal("Open", discrepancy.Status);

        var hold = await service.CreateHoldAsync(
            new CreateCargoHoldRequest("HOLD-DISC-001", cargo.Id, discrepancy.Id,
                "Resolve quantity discrepancy", null), null, CancellationToken.None);
        Assert.Equal(discrepancy.Id, hold.CargoDiscrepancyId);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateHoldAsync(
                new CreateCargoHoldRequest("HOLD-DISC-002", Guid.NewGuid(), discrepancy.Id,
                    "Wrong cargo", null), null, CancellationToken.None));

        var resolved = await service.ResolveDiscrepancyAsync(
            discrepancy.Id, "Recount completed and adjustment approved", null, CancellationToken.None);
        Assert.NotNull(resolved);
        Assert.Equal("Resolved", resolved.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ResolveDiscrepancyAsync(
                discrepancy.Id, "Attempt duplicate resolution", null, CancellationToken.None));
    }
}
