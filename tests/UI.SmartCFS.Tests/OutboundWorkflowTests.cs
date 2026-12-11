using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Outbound.DTOs;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Domain.Entities.Inspection;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Domain.Entities.Outbound;
using UI.SmartCFS.Infrastructure.Features.Outbound;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class OutboundWorkflowTests
{
    [Theory]
    [InlineData(11, "PCS")]
    [InlineData(5, "KG")]
    public async Task OutboundOrderRejectsQuantityOrUnitInconsistentWithCargo(decimal quantity, string unit)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateOrderAsync(
            new CreateOutboundOrderRequest("OUT-INVALID-LINE", customer.Id, null,
                DateTime.UtcNow, null, null,
                new[] { new OutboundOrderLineRequest(cargo.Id, quantity, unit, null) }),
            null, CancellationToken.None));

        Assert.Empty(await db.OutboundOrders.ToListAsync());
        Assert.Empty(await db.OutboundOrderDetails.ToListAsync());
    }

    [Fact]
    public async Task CompletingPartialPickReleasesUnpickedReservationOnly()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        var order = await service.CreateOrderAsync(
            new CreateOutboundOrderRequest("OUT-PARTIAL-001", customer.Id, null,
                DateTime.UtcNow, null, null,
                new[] { new OutboundOrderLineRequest(cargo.Id, 8, "PCS", null) }),
            null, CancellationToken.None);
        await service.UpdateOrderStatusAsync(order.Id, "Approved", null, CancellationToken.None);

        var task = await service.CreatePickingTaskAsync(
            new CreatePickingTaskRequest("PICK-PARTIAL-001", order.Id, cargo.Id,
                location.Id, 6, null, null), CancellationToken.None);

        Assert.Equal(6m, (await db.InventoryBalances.SingleAsync()).QuantityReserved);

        var completed = await service.CompletePickingTaskAsync(
            task.Id, new CompletePickingTaskRequest(4, "Only four units picked"),
            null, CancellationToken.None);

        Assert.NotNull(completed);
        Assert.Equal("Completed", completed.Status);
        Assert.Equal(4m, completed.PickedQuantity);
        var updatedBalance = await db.InventoryBalances.SingleAsync();
        Assert.Equal(10m, updatedBalance.QuantityOnHand);
        Assert.Equal(4m, updatedBalance.QuantityReserved);
        Assert.Equal(0, await db.InventoryMovements.CountAsync());
    }

    [Fact]
    public async Task CompletingPickRejectsCorruptReservedBalanceWithoutChangingTask()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        balance.QuantityReserved = 3;
        var order = new OutboundOrder { OrderCode = "OUT-CORRUPT-COMPLETE", CustomerId = customer.Id, Status = "Approved" };
        var task = new PickingTask
        {
            TaskCode = "PICK-CORRUPT-COMPLETE", OutboundOrderId = order.Id,
            CargoId = cargo.Id, LocationId = location.Id,
            RequestedQuantity = 4, Status = "Pending"
        };
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance, order, task);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CompletePickingTaskAsync(task.Id,
                new CompletePickingTaskRequest(3, "reservation is inconsistent"),
                null, CancellationToken.None));

        Assert.Equal("Pending", (await db.PickingTasks.SingleAsync()).Status);
        Assert.Equal(10m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
        Assert.Equal(3m, (await db.InventoryBalances.SingleAsync()).QuantityReserved);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }

    [Fact]
    public async Task CancellingPendingPickReturnsItsReservedQuantity()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        var order = await service.CreateOrderAsync(
            new CreateOutboundOrderRequest("OUT-CANCEL-001", customer.Id, null,
                DateTime.UtcNow, null, null,
                new[] { new OutboundOrderLineRequest(cargo.Id, 7, "PCS", null) }),
            null, CancellationToken.None);
        await service.UpdateOrderStatusAsync(order.Id, "Approved", null, CancellationToken.None);

        var task = await service.CreatePickingTaskAsync(
            new CreatePickingTaskRequest("PICK-CANCEL-001", order.Id, cargo.Id,
                location.Id, 5, null, null), CancellationToken.None);

        Assert.Equal(5m, (await db.InventoryBalances.SingleAsync()).QuantityReserved);

        var cancelled = await service.CancelPickingTaskAsync(task.Id, null, CancellationToken.None);

        Assert.NotNull(cancelled);
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Equal(0m, (await db.InventoryBalances.SingleAsync()).QuantityReserved);
        Assert.Equal(10m, (await db.InventoryBalances.SingleAsync()).QuantityAvailable);
    }

    private static (Customer Customer, Shipment Shipment, Cargo Cargo,
        Warehouse Warehouse, WarehouseZone Zone, WarehouseLocation Location, InventoryBalance Balance) CreateStock()
    {
        var customer = new Customer { CustomerCode = "CUS-OUT", CompanyName = "Outbound customer" };
        var shipment = new Shipment
        {
            ShipmentCode = "SHIP-OUT", CustomerId = customer.Id, CargoType = "LCL"
        };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-OUT", ShipmentId = shipment.Id, CargoName = "Outbound cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        var warehouse = new Warehouse { WarehouseCode = "WH-OUT", WarehouseName = "Outbound warehouse" };
        var zone = new WarehouseZone { WarehouseId = warehouse.Id, ZoneCode = "A", ZoneName = "Zone A" };
        var location = new WarehouseLocation { ZoneId = zone.Id, LocationCode = "A-01", MaxWeight = 100, MaxVolume = 100 };
        var balance = new InventoryBalance
        {
            CargoId = cargo.Id, LocationId = location.Id,
            QuantityOnHand = 10, QuantityReserved = 0, Status = "Available"
        };
        return (customer, shipment, cargo, warehouse, zone, location, balance);
    }
    [Fact]
    public async Task PickingTasksCannotReserveMoreThanApprovedOrderQuantity()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        var order = await service.CreateOrderAsync(
            new CreateOutboundOrderRequest("OUT-CAP-001", customer.Id, null,
                DateTime.UtcNow, null, null,
                new[] { new OutboundOrderLineRequest(cargo.Id, 8, "PCS", null) }),
            null, CancellationToken.None);
        await service.UpdateOrderStatusAsync(order.Id, "Approved", null, CancellationToken.None);

        await service.CreatePickingTaskAsync(
            new CreatePickingTaskRequest("PICK-CAP-001", order.Id, cargo.Id,
                location.Id, 5, null, null), CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreatePickingTaskAsync(
                new CreatePickingTaskRequest("PICK-CAP-002", order.Id, cargo.Id,
                    location.Id, 4, null, null), CancellationToken.None));

        var currentBalance = await db.InventoryBalances.SingleAsync();
        Assert.Equal(5m, currentBalance.QuantityReserved);
        Assert.Equal(10m, currentBalance.QuantityOnHand);
        Assert.Single(await db.PickingTasks.ToListAsync());
    }

    [Fact]
    public async Task HandoverCannotBeCreatedBeforeOrderIsReleased()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-HO", CompanyName = "Handover customer" };
        var order = new OutboundOrder
        {
            OrderCode = "OUT-HO-001", CustomerId = customer.Id, Status = "ReadyForRelease"
        };
        db.AddRange(customer, order);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateHandoverAsync(
                new CreateCargoHandoverRequest("HO-001", order.Id, "Receiver", null,
                    "51A-12345", "Driver", null, null),
                null, CancellationToken.None));

        Assert.Empty(await db.CargoHandovers.ToListAsync());
    }

    [Fact]
    public async Task ReleasedOrderCanHaveOnlyOneHandoverRecord()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-HO-UNIQUE", CompanyName = "Handover customer" };
        var order = new OutboundOrder
        {
            OrderCode = "OUT-HO-UNIQUE", CustomerId = customer.Id, Status = "Released"
        };
        db.AddRange(customer, order);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        var first = await service.CreateHandoverAsync(
            new CreateCargoHandoverRequest("HO-UNIQUE-001", order.Id, "Receiver A", null,
                "51A-12345", "Driver A", "signature-1", null),
            null, CancellationToken.None);

        Assert.Equal("Completed", first.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateHandoverAsync(
                new CreateCargoHandoverRequest("HO-UNIQUE-002", order.Id, "Receiver B", null,
                    "51B-12345", "Driver B", "signature-2", null),
                null, CancellationToken.None));

        Assert.Single(await db.CargoHandovers.ToListAsync());
        Assert.Equal("HO-UNIQUE-001", (await db.CargoHandovers.SingleAsync()).HandoverCode);
    }

    [Fact]
    public async Task ReleasingOrderDeductsPickedStockAndWritesOutboundMovementOnce()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        balance.QuantityReserved = 6;
        var order = new OutboundOrder
        {
            OrderCode = "OUT-RELEASE-001", CustomerId = customer.Id, Status = "ReadyForRelease"
        };
        var line = new OutboundOrderDetail
        {
            OutboundOrderId = order.Id, CargoId = cargo.Id,
            RequestedQuantity = 6, ApprovedQuantity = 6, Unit = "PCS"
        };
        var releaseCheck = new CargoReleaseCheck
        {
            CheckCode = "REL-001", OutboundOrderId = order.Id, CargoId = cargo.Id,
            CustomsCleared = true, DocumentsVerified = true, PaymentCompleted = true,
            CargoNotOnHold = true, Status = "Passed", CheckedAt = DateTime.UtcNow
        };
        var pickOne = new PickingTask
        {
            TaskCode = "PICK-REL-001", OutboundOrderId = order.Id, CargoId = cargo.Id,
            LocationId = location.Id, RequestedQuantity = 4, PickedQuantity = 4, Status = "Completed"
        };
        var pickTwo = new PickingTask
        {
            TaskCode = "PICK-REL-002", OutboundOrderId = order.Id, CargoId = cargo.Id,
            LocationId = location.Id, RequestedQuantity = 2, PickedQuantity = 2, Status = "Completed"
        };
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance,
            order, line, releaseCheck, pickOne, pickTwo);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        var released = await service.UpdateOrderStatusAsync(
            order.Id, "Released", null, CancellationToken.None);

        Assert.NotNull(released);
        Assert.Equal("Released", released.Status);
        Assert.Equal(6m, released.Lines.Single().ReleasedQuantity);
        var updatedBalance = await db.InventoryBalances.SingleAsync();
        Assert.Equal(4m, updatedBalance.QuantityOnHand);
        Assert.Equal(0m, updatedBalance.QuantityReserved);
        var movements = await db.InventoryMovements.OrderBy(x => x.Quantity).ToListAsync();
        Assert.Equal(2, movements.Count);
        Assert.All(movements, movement =>
        {
            Assert.Equal("OUT", movement.MovementType);
            Assert.Equal("OUT-RELEASE-001", movement.ReferenceCode);
        });
        Assert.Equal(6m, movements.Sum(x => x.Quantity));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateOrderStatusAsync(order.Id, "Released", null, CancellationToken.None));
        Assert.Equal(2, await db.InventoryMovements.CountAsync());
        Assert.Equal(4m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
    }

    [Fact]
    public async Task ReleasingOrderRollsBackAllStockWhenLaterPickHasInsufficientReservation()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        balance.QuantityReserved = 5;
        var order = new OutboundOrder
        {
            OrderCode = "OUT-RELEASE-ATOMIC", CustomerId = customer.Id, Status = "ReadyForRelease"
        };
        var line = new OutboundOrderDetail
        {
            OutboundOrderId = order.Id, CargoId = cargo.Id,
            RequestedQuantity = 6, ApprovedQuantity = 6, Unit = "PCS"
        };
        var firstPick = new PickingTask
        {
            TaskCode = "PICK-ATOMIC-001", OutboundOrderId = order.Id, CargoId = cargo.Id,
            LocationId = location.Id, RequestedQuantity = 3, PickedQuantity = 3, Status = "Completed"
        };
        var secondPick = new PickingTask
        {
            TaskCode = "PICK-ATOMIC-002", OutboundOrderId = order.Id, CargoId = cargo.Id,
            LocationId = location.Id, RequestedQuantity = 3, PickedQuantity = 3, Status = "Completed"
        };
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance,
            order, line, firstPick, secondPick);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateOrderStatusAsync(order.Id, "Released", null, CancellationToken.None));

        await db.Entry(order).ReloadAsync();
        await db.Entry(balance).ReloadAsync();
        await db.Entry(line).ReloadAsync();
        Assert.Equal("ReadyForRelease", order.Status);
        Assert.Equal(10m, balance.QuantityOnHand);
        Assert.Equal(5m, balance.QuantityReserved);
        Assert.Equal(0m, line.ReleasedQuantity);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }

    [Fact]
    public async Task QuantityMismatchCannotPassOutboundInspectionOrAdvanceOrder()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        var order = await service.CreateOrderAsync(
            new CreateOutboundOrderRequest("OUT-INSP-001", customer.Id, null,
                DateTime.UtcNow, null, null,
                new[] { new OutboundOrderLineRequest(cargo.Id, 8, "PCS", null) }),
            null, CancellationToken.None);
        await service.UpdateOrderStatusAsync(order.Id, "Approved", null, CancellationToken.None);

        var inspection = await service.CreateInspectionAsync(
            new CreateOutboundInspectionRequest("INSP-001", order.Id, cargo.Id,
                8, 7, "Damaged packaging", true, null), null, CancellationToken.None);

        Assert.False(inspection.IsPassed);
        Assert.Equal("Completed", inspection.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateOrderStatusAsync(order.Id, "Inspected", null, CancellationToken.None));
        Assert.Equal("Approved", (await db.OutboundOrders.SingleAsync()).Status);
    }

    [Fact]
    public async Task ActiveCargoHoldBlocksTransitionToReadyForRelease()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        var order = new OutboundOrder
        {
            OrderCode = "OUT-HOLD-BLOCK-001", CustomerId = customer.Id, Status = "Inspected"
        };
        var line = new OutboundOrderDetail
        {
            OutboundOrderId = order.Id, CargoId = cargo.Id,
            RequestedQuantity = 6, ApprovedQuantity = 6, Unit = "PCS"
        };
        var check = new CargoReleaseCheck
        {
            CheckCode = "REL-HOLD-001", OutboundOrderId = order.Id, CargoId = cargo.Id,
            CustomsCleared = true, DocumentsVerified = true, PaymentCompleted = true,
            CargoNotOnHold = true, Status = "Passed"
        };
        var picking = new PickingTask
        {
            TaskCode = "PICK-HOLD-001", OutboundOrderId = order.Id, CargoId = cargo.Id,
            LocationId = location.Id, RequestedQuantity = 6, PickedQuantity = 6, Status = "Completed"
        };
        var hold = new CargoHold
        {
            HoldCode = "HOLD-BLOCK-001", CargoId = cargo.Id, HoldReason = "Quality investigation",
            Status = "Active"
        };
        balance.QuantityReserved = 6;
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance,
            order, line, check, picking, hold);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateOrderStatusAsync(order.Id, "ReadyForRelease", null, CancellationToken.None));

        Assert.Equal("Inspected", (await db.OutboundOrders.SingleAsync()).Status);
        Assert.Equal(10m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }




    [Fact]
    public async Task LatestFailedOutboundInspectionOverridesOlderPassedInspection()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        var order = new OutboundOrder { OrderCode = "OUT-INSPECT-LATEST", CustomerId = customer.Id, Status = "Picking" };
        var line = new OutboundOrderDetail
        {
            OutboundOrderId = order.Id, CargoId = cargo.Id,
            RequestedQuantity = 5, ApprovedQuantity = 5, Unit = "PCS"
        };
        var passed = new OutboundInspection
        {
            InspectionCode = "OUT-INSP-OLD-PASS", OutboundOrderId = order.Id, CargoId = cargo.Id,
            ExpectedQuantity = 5, ActualQuantity = 5, IsPassed = true, Status = "Completed",
            InspectedAt = DateTime.UtcNow.AddMinutes(-5)
        };
        var failed = new OutboundInspection
        {
            InspectionCode = "OUT-INSP-NEW-FAIL", OutboundOrderId = order.Id, CargoId = cargo.Id,
            ExpectedQuantity = 5, ActualQuantity = 4, IsPassed = false, Status = "Completed",
            InspectedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance, order, line, passed, failed);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateOrderStatusAsync(order.Id, "Inspected", null, CancellationToken.None));

        Assert.Equal("Picking", (await db.OutboundOrders.SingleAsync()).Status);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }

    [Fact]
    public async Task LatestBlockedReleaseCheckOverridesOlderPassedCheck()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        var order = new OutboundOrder { OrderCode = "OUT-RELEASE-LATEST", CustomerId = customer.Id, Status = "Inspected" };
        var line = new OutboundOrderDetail
        {
            OutboundOrderId = order.Id, CargoId = cargo.Id,
            RequestedQuantity = 5, ApprovedQuantity = 5, Unit = "PCS"
        };
        var passed = new CargoReleaseCheck
        {
            CheckCode = "REL-OLD-PASS", OutboundOrderId = order.Id, CargoId = cargo.Id,
            CustomsCleared = true, DocumentsVerified = true, PaymentCompleted = true,
            CargoNotOnHold = true, Status = "Passed", CheckedAt = DateTime.UtcNow.AddMinutes(-5)
        };
        var blocked = new CargoReleaseCheck
        {
            CheckCode = "REL-NEW-BLOCK", OutboundOrderId = order.Id, CargoId = cargo.Id,
            CustomsCleared = false, DocumentsVerified = true, PaymentCompleted = true,
            CargoNotOnHold = true, Status = "Blocked", CheckedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance, order, line, passed, blocked);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateOrderStatusAsync(order.Id, "ReadyForRelease", null, CancellationToken.None));

        Assert.Equal("Inspected", (await db.OutboundOrders.SingleAsync()).Status);
        Assert.Equal(10m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }

    [Fact]
    public async Task CancellingPickRejectsCorruptReservedBalanceWithoutChangingTask()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, shipment, cargo, warehouse, zone, location, balance) = CreateStock();
        balance.QuantityOnHand = 5;
        balance.QuantityReserved = 6;
        var order = new OutboundOrder
        {
            OrderCode = "OUT-CORRUPT-CANCEL", CustomerId = customer.Id, Status = "Approved"
        };
        var task = new PickingTask
        {
            TaskCode = "PICK-CORRUPT-CANCEL", OutboundOrderId = order.Id,
            CargoId = cargo.Id, LocationId = location.Id,
            RequestedQuantity = 1, Status = "Pending"
        };
        db.AddRange(customer, shipment, cargo, warehouse, zone, location, balance, order, task);
        await db.SaveChangesAsync();

        var service = new OutboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CancelPickingTaskAsync(task.Id, null, CancellationToken.None));

        Assert.Equal("Pending", (await db.PickingTasks.SingleAsync()).Status);
        var unchanged = await db.InventoryBalances.SingleAsync();
        Assert.Equal(5m, unchanged.QuantityOnHand);
        Assert.Equal(6m, unchanged.QuantityReserved);
    }

}
