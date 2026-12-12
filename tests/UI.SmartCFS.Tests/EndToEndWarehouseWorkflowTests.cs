using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Inbound.DTOs;
using UI.SmartCFS.Application.Features.Outbound.DTOs;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Domain.Entities.Inspection;
using UI.SmartCFS.Infrastructure.Features.Inbound;
using UI.SmartCFS.Infrastructure.Features.Outbound;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class EndToEndWarehouseWorkflowTests
{
    [Fact]
    public async Task InboundPutawayToOutboundHandoverMaintainsStockLedger()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-E2E", CompanyName = "E2E customer" };
        var warehouse = new Warehouse { WarehouseCode = "WH-E2E", WarehouseName = "E2E warehouse" };
        var zone = new WarehouseZone { WarehouseId = warehouse.Id, ZoneCode = "A", ZoneName = "Zone A" };
        var location = new WarehouseLocation
        {
            ZoneId = zone.Id, LocationCode = "A-01", MaxWeight = 1000, MaxVolume = 1000
        };
        db.AddRange(customer, warehouse, zone, location);
        await db.SaveChangesAsync();

        var inbound = new InboundService(db);
        var shipment = await inbound.CreateShipmentAsync(
            new CreateShipmentRequest("SHIP-E2E-001", customer.Id, "End-to-end workflow", "LCL", DateTime.UtcNow),
            CancellationToken.None);
        var cargo = await inbound.CreateCargoAsync(
            new CreateCargoRequest("CARGO-E2E-001", shipment.Id, "Test cargo", "123456", null,
                10, "PCS", 100, 10), CancellationToken.None);
        var container = await inbound.CreateContainerAsync(
            new CreateContainerRequest("CONT-E2E-001", "20GP", 1000, "SEAL-E2E", DateTime.UtcNow),
            CancellationToken.None);
        await inbound.CreateBillOfLadingAsync(
            new CreateBillOfLadingRequest("BL-E2E-001", shipment.Id, "Shipper", "Consignee",
                null, "SGN", "HCM", DateTime.UtcNow), CancellationToken.None);
        var receipt = await inbound.CreateReceiptAsync(
            new CreateInboundReceiptRequest("RCV-E2E-001", shipment.Id, container.Id,
                DateTime.UtcNow, "Received in good condition"), null, CancellationToken.None);

        // Record physical receipt inspection before posting stock to inventory.
        db.CargoInspections.Add(new CargoInspection
        {
            InspectionCode = "INSP-INBOUND-E2E-001",
            CargoId = cargo.Id,
            InboundReceiptId = receipt.Id,
            InspectionType = "Inbound",
            ExpectedQuantity = 10,
            ActualQuantity = 10,
            Condition = "Good",
            Status = "Completed",
            InspectedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var stored = await inbound.PutawayReceiptAsync(
            receipt.Id,
            new PutawayInboundReceiptRequest(new[]
            {
                new InboundPutawayLineRequest(cargo.Id, location.Id, 10, "Putaway to A-01")
            }), null, CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal("Stored", stored.Status);
        Assert.Equal(10m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
        Assert.Single(await db.InventoryMovements.Where(x => x.MovementType == "IN").ToListAsync());

        var outbound = new OutboundService(db);
        var order = await outbound.CreateOrderAsync(
            new CreateOutboundOrderRequest("OUT-E2E-001", customer.Id, "REF-E2E",
                DateTime.UtcNow, DateTime.UtcNow, "End-to-end outbound",
                new[] { new OutboundOrderLineRequest(cargo.Id, 6, "PCS", null) }),
            null, CancellationToken.None);

        order = (await outbound.UpdateOrderStatusAsync(order.Id, "Approved", null, CancellationToken.None))!;
        Assert.Equal("Approved", order.Status);

        var picking = await outbound.CreatePickingTaskAsync(
            new CreatePickingTaskRequest("PICK-E2E-001", order.Id, cargo.Id, location.Id,
                6, null, "Pick six units"), CancellationToken.None);
        Assert.Equal(6m, (await db.InventoryBalances.SingleAsync()).QuantityReserved);

        order = (await outbound.UpdateOrderStatusAsync(order.Id, "Picking", null, CancellationToken.None))!;
        var completedPick = await outbound.CompletePickingTaskAsync(
            picking.Id, new CompletePickingTaskRequest(6, "Six units picked"), null, CancellationToken.None);
        Assert.NotNull(completedPick);
        Assert.Equal("Completed", completedPick.Status);
        Assert.Equal(10m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);

        var inspection = await outbound.CreateInspectionAsync(
            new CreateOutboundInspectionRequest("OUT-INSP-E2E-001", order.Id, cargo.Id,
                6, 6, "Good", true, "Quantity and condition verified"), null, CancellationToken.None);
        Assert.True(inspection.IsPassed);

        order = (await outbound.UpdateOrderStatusAsync(order.Id, "Inspected", null, CancellationToken.None))!;
        Assert.Equal("Inspected", order.Status);

        var releaseCheck = await outbound.CreateReleaseCheckAsync(
            new CreateReleaseCheckRequest("REL-E2E-001", order.Id, cargo.Id,
                true, true, true, "Customs, documents and payment verified"), null, CancellationToken.None);
        Assert.Equal("Passed", releaseCheck.Status);

        order = (await outbound.UpdateOrderStatusAsync(order.Id, "ReadyForRelease", null, CancellationToken.None))!;
        Assert.Equal("ReadyForRelease", order.Status);
        order = (await outbound.UpdateOrderStatusAsync(order.Id, "Released", null, CancellationToken.None))!;
        Assert.Equal("Released", order.Status);
        Assert.Equal(6m, order.Lines.Single().ReleasedQuantity);

        var balance = await db.InventoryBalances.SingleAsync();
        Assert.Equal(4m, balance.QuantityOnHand);
        Assert.Equal(0m, balance.QuantityReserved);
        var movements = await db.InventoryMovements.OrderBy(x => x.MovementDate).ToListAsync();
        Assert.Equal(2, movements.Count);
        Assert.Equal(10m, movements.Single(x => x.MovementType == "IN").Quantity);
        Assert.Equal(6m, movements.Single(x => x.MovementType == "OUT").Quantity);
        Assert.Equal("OUT-E2E-001", movements.Single(x => x.MovementType == "OUT").ReferenceCode);

        var handover = await outbound.CreateHandoverAsync(
            new CreateCargoHandoverRequest("HO-E2E-001", order.Id, "Receiver", "0900000000",
                "51A-12345", "Driver", "SIGN-E2E", "Cargo handed over"), null, CancellationToken.None);
        Assert.Equal("Completed", handover.Status);
        Assert.Equal("Receiver", handover.RecipientName);
        Assert.Single(await outbound.GetHandoversAsync(order.Id, CancellationToken.None));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            outbound.CreateHandoverAsync(
                new CreateCargoHandoverRequest("HO-E2E-002", order.Id, "Another receiver",
                    null, null, null, null, null), null, CancellationToken.None));
    }

    [Fact]
    public async Task InboundReceiptSupportsMultiplePartialPutawaysAcrossLocations()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-PARTIAL", CompanyName = "Partial receipt customer" };
        var warehouse = new Warehouse { WarehouseCode = "WH-PARTIAL", WarehouseName = "Partial receipt warehouse" };
        var zone = new WarehouseZone { WarehouseId = warehouse.Id, ZoneCode = "P", ZoneName = "Partial zone" };
        var firstLocation = new WarehouseLocation
        {
            ZoneId = zone.Id, LocationCode = "P-01", MaxWeight = 1000, MaxVolume = 1000
        };
        var secondLocation = new WarehouseLocation
        {
            ZoneId = zone.Id, LocationCode = "P-02", MaxWeight = 1000, MaxVolume = 1000
        };
        db.AddRange(customer, warehouse, zone, firstLocation, secondLocation);
        await db.SaveChangesAsync();

        var inbound = new InboundService(db);
        var shipment = await inbound.CreateShipmentAsync(
            new CreateShipmentRequest("SHIP-PARTIAL-001", customer.Id, "Partial receipt workflow", "LCL", DateTime.UtcNow),
            CancellationToken.None);
        var cargo = await inbound.CreateCargoAsync(
            new CreateCargoRequest("CARGO-PARTIAL-001", shipment.Id, "Partial receipt cargo", "123456", null,
                10, "PCS", 100, 10), CancellationToken.None);
        var container = await inbound.CreateContainerAsync(
            new CreateContainerRequest("CONT-PARTIAL-001", "20GP", 1000, "SEAL-PARTIAL", DateTime.UtcNow),
            CancellationToken.None);
        var receipt = await inbound.CreateReceiptAsync(
            new CreateInboundReceiptRequest("RCV-PARTIAL-001", shipment.Id, container.Id,
                DateTime.UtcNow, "Physical receipt is split across locations"), null, CancellationToken.None);

        db.CargoInspections.Add(new CargoInspection
        {
            InspectionCode = "INSP-PARTIAL-001",
            CargoId = cargo.Id,
            InboundReceiptId = receipt.Id,
            InspectionType = "Inbound",
            ExpectedQuantity = 10,
            ActualQuantity = 8,
            Condition = "Short received",
            Status = "Completed",
            InspectedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var firstPutaway = await inbound.PutawayReceiptAsync(
            receipt.Id,
            new PutawayInboundReceiptRequest(new[]
            {
                new InboundPutawayLineRequest(cargo.Id, firstLocation.Id, 3, "First batch")
            }), null, CancellationToken.None);

        Assert.NotNull(firstPutaway);
        Assert.Equal("Partial", firstPutaway.Status);
        Assert.Equal(3m, await db.InventoryBalances
            .Where(x => x.CargoId == cargo.Id)
            .SumAsync(x => x.QuantityOnHand));
        Assert.Equal(3m, await db.InventoryMovements
            .Where(x => x.ReferenceCode == receipt.ReceiptCode && x.MovementType == "IN")
            .SumAsync(x => x.Quantity));

        var secondPutaway = await inbound.PutawayReceiptAsync(
            receipt.Id,
            new PutawayInboundReceiptRequest(new[]
            {
                new InboundPutawayLineRequest(cargo.Id, secondLocation.Id, 5, "Second batch")
            }), null, CancellationToken.None);

        Assert.NotNull(secondPutaway);
        Assert.Equal("Stored", secondPutaway.Status);
        Assert.Equal(8m, await db.InventoryBalances
            .Where(x => x.CargoId == cargo.Id)
            .SumAsync(x => x.QuantityOnHand));
        Assert.Equal(8m, await db.InventoryMovements
            .Where(x => x.ReferenceCode == receipt.ReceiptCode && x.MovementType == "IN")
            .SumAsync(x => x.Quantity));
        Assert.Equal(2, await db.InventoryMovements
            .CountAsync(x => x.ReferenceCode == receipt.ReceiptCode && x.MovementType == "IN"));
        Assert.Equal(3m, (await db.InventoryBalances.SingleAsync(x => x.LocationId == firstLocation.Id)).QuantityOnHand);
        Assert.Equal(5m, (await db.InventoryBalances.SingleAsync(x => x.LocationId == secondLocation.Id)).QuantityOnHand);
    }

}
