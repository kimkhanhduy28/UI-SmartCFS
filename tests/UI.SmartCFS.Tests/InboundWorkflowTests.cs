using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Inbound.DTOs;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.Inspection;
using UI.SmartCFS.Domain.Entities.Inventory;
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
    [Fact]
    public async Task PutawayRejectsCapacityOverflowWithoutPartiallyWritingStock()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-PUT", CompanyName = "Putaway customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-PUT", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = "CONT-PUT", ContainerType = "20GP" };
        var warehouse = new Warehouse { WarehouseCode = "WH-PUT", WarehouseName = "Putaway warehouse" };
        var zone = new WarehouseZone { WarehouseId = warehouse.Id, ZoneCode = "Z1", ZoneName = "Zone 1" };
        var location = new WarehouseLocation { ZoneId = zone.Id, LocationCode = "A-01", MaxWeight = 5, MaxVolume = 10 };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-PUT", ShipmentId = shipment.Id, CargoName = "Putaway cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        var receipt = new InboundReceipt
        {
            ReceiptCode = "RCV-PUT", ShipmentId = shipment.Id, ContainerId = container.Id,
            ReceivedAt = DateTime.UtcNow, Status = "Pending"
        };
        var inspection = new CargoInspection
        {
            InspectionCode = "INSP-PUT", CargoId = cargo.Id, InboundReceiptId = receipt.Id,
            InspectionType = "Inbound", ExpectedQuantity = 10, ActualQuantity = 10,
            Condition = "Good", Status = "Completed", InspectedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, container, warehouse, zone, location, cargo, receipt, inspection);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        var tooMuch = new PutawayInboundReceiptRequest(new[]
        {
            new InboundPutawayLineRequest(cargo.Id, location.Id, 6, "over capacity")
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PutawayReceiptAsync(receipt.Id, tooMuch, null, CancellationToken.None));

        Assert.Equal("Pending", (await db.InboundReceipts.SingleAsync(x => x.Id == receipt.Id)).Status);
        Assert.Empty(await db.InventoryBalances.ToListAsync());
        Assert.Empty(await db.InventoryMovements.ToListAsync());

        var corruptBalance = new UI.SmartCFS.Domain.Entities.Inventory.InventoryBalance
        {
            CargoId = cargo.Id, LocationId = location.Id,
            QuantityOnHand = 5, QuantityReserved = 6, Status = "Available"
        };
        db.InventoryBalances.Add(corruptBalance);
        await db.SaveChangesAsync();

        var valid = new PutawayInboundReceiptRequest(new[]
        {
            new InboundPutawayLineRequest(cargo.Id, location.Id, 5, "valid putaway")
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PutawayReceiptAsync(receipt.Id, valid, null, CancellationToken.None));
        var unchangedCorruptBalance = await db.InventoryBalances.SingleAsync();
        Assert.Equal(5m, unchangedCorruptBalance.QuantityOnHand);
        Assert.Equal(6m, unchangedCorruptBalance.QuantityReserved);
        Assert.Empty(await db.InventoryMovements.ToListAsync());

        db.InventoryBalances.Remove(corruptBalance);
        await db.SaveChangesAsync();

        var stored = await service.PutawayReceiptAsync(receipt.Id, valid, null, CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal("Partial", stored.Status);
        Assert.Equal(5m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
        Assert.Equal(1, await db.InventoryMovements.CountAsync(x => x.MovementType == "IN"));

        var secondLocation = new WarehouseLocation
        {
            ZoneId = zone.Id, LocationCode = "A-02", MaxWeight = 5, MaxVolume = 10
        };
        db.WarehouseLocations.Add(secondLocation);
        await db.SaveChangesAsync();
        var remaining = await service.PutawayReceiptAsync(receipt.Id,
            new PutawayInboundReceiptRequest(new[]
            {
                new InboundPutawayLineRequest(cargo.Id, secondLocation.Id, 5, "remaining quantity")
            }), null, CancellationToken.None);

        Assert.NotNull(remaining);
        Assert.Equal("Stored", remaining.Status);
        Assert.Equal(10m, await db.InventoryBalances.SumAsync(x => x.QuantityOnHand));
        Assert.Equal(2, await db.InventoryMovements.CountAsync(x => x.MovementType == "IN"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PutawayReceiptAsync(receipt.Id, valid, null, CancellationToken.None));
        Assert.Equal(10m, await db.InventoryBalances.SumAsync(x => x.QuantityOnHand));
        Assert.Equal(2, await db.InventoryMovements.CountAsync(x => x.MovementType == "IN"));
    }


    [Fact]
    public async Task InboundReceiptSupportsMultiplePartialPutawaysUntilInspectedQuantityIsStored()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-PARTIAL", CompanyName = "Partial customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-PARTIAL", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = "CONT-PARTIAL", ContainerType = "20GP" };
        var warehouse = new Warehouse { WarehouseCode = "WH-PARTIAL", WarehouseName = "Partial warehouse" };
        var zone = new WarehouseZone { WarehouseId = warehouse.Id, ZoneCode = "Z1", ZoneName = "Zone 1" };
        var location = new WarehouseLocation { ZoneId = zone.Id, LocationCode = "A-01", MaxWeight = 100, MaxVolume = 100 };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-PARTIAL", ShipmentId = shipment.Id, CargoName = "Partial cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        var receipt = new InboundReceipt
        {
            ReceiptCode = "RCV-PARTIAL", ShipmentId = shipment.Id, ContainerId = container.Id,
            Status = "Pending"
        };
        var inspection = new CargoInspection
        {
            InspectionCode = "INSP-PARTIAL", CargoId = cargo.Id, InboundReceiptId = receipt.Id,
            ExpectedQuantity = 10, ActualQuantity = 8, Status = "Completed", InspectedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, container, warehouse, zone, location, cargo, receipt, inspection);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        var firstBatch = await service.PutawayReceiptAsync(receipt.Id,
            new PutawayInboundReceiptRequest(new[]
            {
                new InboundPutawayLineRequest(cargo.Id, location.Id, 3, "First batch")
            }), null, CancellationToken.None);

        Assert.NotNull(firstBatch);
        Assert.Equal("Partial", firstBatch.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateReceiptAsync(receipt.Id,
                new UpdateInboundReceiptRequest("RCV-RENAMED", shipment.Id, container.Id,
                    receipt.ReceivedAt, "Partial", receipt.Notes), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DeleteReceiptAsync(receipt.Id, CancellationToken.None));
        Assert.Equal(3m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
        Assert.Equal(3m, await db.InventoryMovements.Where(x => x.ReferenceCode == receipt.ReceiptCode).SumAsync(x => x.Quantity));

        var secondBatch = await service.PutawayReceiptAsync(receipt.Id,
            new PutawayInboundReceiptRequest(new[]
            {
                new InboundPutawayLineRequest(cargo.Id, location.Id, 5, "Second batch")
            }), null, CancellationToken.None);

        Assert.NotNull(secondBatch);
        Assert.Equal("Stored", secondBatch.Status);
        Assert.Equal(8m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
        Assert.Equal(8m, await db.InventoryMovements.Where(x => x.ReferenceCode == receipt.ReceiptCode).SumAsync(x => x.Quantity));
        Assert.Equal(2, await db.InventoryMovements.CountAsync(x => x.ReferenceCode == receipt.ReceiptCode));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PutawayReceiptAsync(receipt.Id,
                new PutawayInboundReceiptRequest(new[]
                {
                    new InboundPutawayLineRequest(cargo.Id, location.Id, 1, "Duplicate over-receipt")
                }), null, CancellationToken.None));
        Assert.Equal(8m, (await db.InventoryBalances.SingleAsync()).QuantityOnHand);
        Assert.Equal(2, await db.InventoryMovements.CountAsync(x => x.ReferenceCode == receipt.ReceiptCode));
    }

    [Fact]
    public async Task ReceiptReconciliationReportsShortageAndPartialPutawayWithoutPostingStock()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-REC", CompanyName = "Reconciliation customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-REC", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = "CONT-REC", ContainerType = "20GP" };
        var cargo = new Cargo { CargoCode = "CARGO-REC", ShipmentId = shipment.Id, CargoName = "Reconciliation cargo", Quantity = 10, Unit = "PCS" };
        var receipt = new InboundReceipt { ReceiptCode = "RCV-REC", ShipmentId = shipment.Id, ContainerId = container.Id, Status = "Partial" };
        var inspection = new CargoInspection { InspectionCode = "INSP-REC", CargoId = cargo.Id, InboundReceiptId = receipt.Id,
            ExpectedQuantity = 10, ActualQuantity = 8, Status = "Completed", InspectedAt = DateTime.UtcNow };
        db.AddRange(customer, shipment, container, cargo, receipt, inspection);
        await db.SaveChangesAsync();
        db.InventoryMovements.Add(new UI.SmartCFS.Domain.Entities.Inventory.InventoryMovement {
            CargoId = cargo.Id, MovementType = "IN", Quantity = 3, ReferenceCode = receipt.ReceiptCode, MovementDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        var result = await service.GetReceiptReconciliationAsync(receipt.Id, CancellationToken.None);

        Assert.NotNull(result);
        var line = Assert.Single(result.Lines);
        Assert.Equal(10m, line.DeclaredQuantity);
        Assert.Equal(10m, line.InspectedExpectedQuantity);
        Assert.Equal(8m, line.ActualQuantity);
        Assert.Equal(3m, line.PutawayQuantity);
        Assert.Equal(5m, line.RemainingQuantity);
        Assert.Equal(-2m, line.VarianceQuantity);
        Assert.Equal("Shortage", line.ReconciliationStatus);
        Assert.Equal(0, await db.InventoryBalances.CountAsync());
    }

    [Fact]
    public async Task InboundReceiptCannotChangeShipmentOrContainerAfterInspectionExists()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-RCV-LOCK", CompanyName = "Receipt lock customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-RCV-LOCK", CustomerId = customer.Id, CargoType = "LCL" };
        var otherShipment = new Shipment { ShipmentCode = "SHIP-RCV-OTHER", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = "CONT-RCV-LOCK", ContainerType = "20GP" };
        var otherContainer = new Container { ContainerNumber = "CONT-RCV-OTHER", ContainerType = "40HC" };
        var receipt = new InboundReceipt
        {
            ReceiptCode = "RCV-LOCK-001", ShipmentId = shipment.Id, ContainerId = container.Id,
            Status = "Pending"
        };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-RCV-LOCK", ShipmentId = shipment.Id, CargoName = "Inspected cargo",
            Quantity = 5, Unit = "PCS"
        };
        var inspection = new CargoInspection
        {
            InspectionCode = "INSP-RCV-LOCK", CargoId = cargo.Id, InboundReceiptId = receipt.Id,
            ExpectedQuantity = 5, ActualQuantity = 4, Status = "Completed", InspectedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, otherShipment, container, otherContainer, receipt, cargo, inspection);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateReceiptAsync(receipt.Id,
                new UpdateInboundReceiptRequest(receipt.ReceiptCode, otherShipment.Id, otherContainer.Id,
                    receipt.ReceivedAt, receipt.Status, receipt.Notes), CancellationToken.None));

        var unchanged = await db.InboundReceipts.SingleAsync(x => x.Id == receipt.Id);
        Assert.Equal(shipment.Id, unchanged.ShipmentId);
        Assert.Equal(container.Id, unchanged.ContainerId);
        Assert.Equal(1, await db.CargoInspections.CountAsync(x => x.InboundReceiptId == receipt.Id));
    }


    [Fact]
    public async Task CargoWithHoldCannotBeDeletedMovedOrHaveQuantityChanged()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-HOLD", CompanyName = "Hold customer" };
        var otherCustomer = new Customer { CustomerCode = "CUS-HOLD-2", CompanyName = "Other customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-HOLD", CustomerId = customer.Id, CargoType = "LCL" };
        var otherShipment = new Shipment { ShipmentCode = "SHIP-HOLD-2", CustomerId = otherCustomer.Id, CargoType = "LCL" };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-HOLD", ShipmentId = shipment.Id, CargoName = "Held cargo",
            Quantity = 10, Unit = "PCS"
        };
        var hold = new CargoHold
        {
            HoldCode = "HOLD-CARGO-1", CargoId = cargo.Id,
            HoldReason = "Quality review", Status = "Active"
        };
        db.AddRange(customer, otherCustomer, shipment, otherShipment, cargo, hold);
        await db.SaveChangesAsync();

        var service = new InboundService(db);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DeleteCargoAsync(cargo.Id, CancellationToken.None));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateCargoAsync(
                cargo.Id,
                new UpdateCargoRequest(cargo.CargoCode, otherShipment.Id, cargo.CargoName, null, null,
                    cargo.Quantity, cargo.Unit, cargo.GrossWeight, cargo.Volume),
                CancellationToken.None));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateCargoAsync(
                cargo.Id,
                new UpdateCargoRequest(cargo.CargoCode, shipment.Id, cargo.CargoName, null, null,
                    cargo.Quantity + 1, cargo.Unit, cargo.GrossWeight, cargo.Volume),
                CancellationToken.None));

        Assert.True(await db.Cargoes.AnyAsync(x => x.Id == cargo.Id));
        Assert.True(await db.CargoHolds.AnyAsync(x => x.Id == hold.Id && x.Status == "Active"));
    }


    [Fact]
    public async Task ContainerIdentityCannotChangeAfterInboundReceiptExists()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-CONT-HIST", CompanyName = "Container history customer" };
        var shipment = new Shipment
        {
            ShipmentCode = "SHIP-CONT-HIST",
            CustomerId = customer.Id,
            CargoType = "LCL"
        };
        var container = new Container
        {
            ContainerNumber = "CONT-HIST-001",
            ContainerType = "20GP",
            MaxWeight = 28000
        };
        var receipt = new InboundReceipt
        {
            ReceiptCode = "RCV-CONT-HIST",
            ShipmentId = shipment.Id,
            ContainerId = container.Id,
            ReceivedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, container, receipt);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateContainerAsync(
                container.Id,
                new UpdateContainerRequest("CONT-CHANGED", "40HC", 30000, container.SealNumber,
                    container.Status, container.ArrivalDate),
                CancellationToken.None));

        var unchanged = await db.Containers.SingleAsync(x => x.Id == container.Id);
        Assert.Equal("CONT-HIST-001", unchanged.ContainerNumber);
        Assert.Equal("20GP", unchanged.ContainerType);
        Assert.Equal(28000m, unchanged.MaxWeight);

        var sealUpdate = await service.UpdateContainerAsync(
            container.Id,
            new UpdateContainerRequest(container.ContainerNumber, container.ContainerType,
                container.MaxWeight, "SEAL-UPDATED", "Arrived", DateTime.UtcNow),
            CancellationToken.None);

        Assert.NotNull(sealUpdate);
        Assert.Equal("SEAL-UPDATED", sealUpdate.SealNumber);
    }


    [Fact]
    public async Task BillOfLadingIdentityCannotChangeAfterReceiptExists()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-BL-HIST", CompanyName = "B/L history customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-BL-HIST", CustomerId = customer.Id, CargoType = "LCL" };
        var otherShipment = new Shipment { ShipmentCode = "SHIP-BL-OTHER", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = "CONT-BL-HIST", ContainerType = "20GP" };
        var bill = new BillOfLading { BLNumber = "BL-HIST-001", ShipmentId = shipment.Id };
        var receipt = new InboundReceipt
        {
            ReceiptCode = "RCV-BL-HIST", ShipmentId = shipment.Id,
            ContainerId = container.Id, ReceivedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, otherShipment, container, bill, receipt);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateBillOfLadingAsync(
                bill.Id,
                new UpdateBillOfLadingRequest("BL-CHANGED", otherShipment.Id, "Shipper", "Consignee",
                    null, "SGN", "HCM", DateTime.UtcNow),
                CancellationToken.None));

        var unchanged = await db.BillOfLadings.SingleAsync(x => x.Id == bill.Id);
        Assert.Equal("BL-HIST-001", unchanged.BLNumber);
        Assert.Equal(shipment.Id, unchanged.ShipmentId);
    }

    [Fact]
    public async Task BillOfLadingCannotBeDeletedAfterReceiptExists()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-BL-DEL", CompanyName = "B/L delete customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-BL-DEL", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = "CONT-BL-DEL", ContainerType = "20GP" };
        var bill = new BillOfLading { BLNumber = "BL-DEL-001", ShipmentId = shipment.Id };
        var receipt = new InboundReceipt
        {
            ReceiptCode = "RCV-BL-DEL", ShipmentId = shipment.Id,
            ContainerId = container.Id, ReceivedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, container, bill, receipt);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DeleteBillOfLadingAsync(bill.Id, CancellationToken.None));

        Assert.True(await db.BillOfLadings.AnyAsync(x => x.Id == bill.Id));
    }


    [Theory]
    [InlineData("MissingInspection")]
    [InlineData("ExceedsInspectedQuantity")]
    [InlineData("UnresolvedDiscrepancy")]
    [InlineData("ActiveHold")]
    public async Task PutawayRequiresVerifiedAndReleasedPhysicalInspection(string scenario)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = $"CUS-GATE-{scenario}", CompanyName = "Inspection gate customer" };
        var shipment = new Shipment { ShipmentCode = $"SHIP-GATE-{scenario}", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = $"CONT-GATE-{scenario}", ContainerType = "20GP" };
        var warehouse = new Warehouse { WarehouseCode = $"WH-GATE-{scenario}", WarehouseName = "Inspection gate warehouse" };
        var zone = new WarehouseZone { WarehouseId = warehouse.Id, ZoneCode = "Z1", ZoneName = "Zone 1" };
        var location = new WarehouseLocation { ZoneId = zone.Id, LocationCode = "A-01", MaxWeight = 1000, MaxVolume = 1000 };
        var cargo = new Cargo
        {
            CargoCode = $"CARGO-GATE-{scenario}", ShipmentId = shipment.Id, CargoName = "Gate test cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        var receipt = new InboundReceipt
        {
            ReceiptCode = $"RCV-GATE-{scenario}", ShipmentId = shipment.Id, ContainerId = container.Id,
            ReceivedAt = DateTime.UtcNow, Status = "Pending"
        };

        db.AddRange(customer, shipment, container, warehouse, zone, location, cargo, receipt);

        CargoInspection? inspection = null;
        if (scenario != "MissingInspection")
        {
            inspection = new CargoInspection
            {
                InspectionCode = $"INSP-GATE-{scenario}", CargoId = cargo.Id, InboundReceiptId = receipt.Id,
                InspectionType = "Inbound", ExpectedQuantity = 10,
                ActualQuantity = scenario == "ExceedsInspectedQuantity" ? 4 : 10,
                Condition = "Good", Status = "Completed", InspectedAt = DateTime.UtcNow
            };
            db.CargoInspections.Add(inspection);
        }

        if (scenario == "UnresolvedDiscrepancy")
        {
            db.CargoDiscrepancies.Add(new CargoDiscrepancy
            {
                DiscrepancyCode = "DISC-GATE-001", CargoInspectionId = inspection!.Id, CargoId = cargo.Id,
                DiscrepancyType = "Quantity", ExpectedQuantity = 10, ActualQuantity = 9,
                Description = "Quantity mismatch", Severity = "High", Status = "Open"
            });
        }

        if (scenario == "ActiveHold")
        {
            db.CargoHolds.Add(new CargoHold
            {
                HoldCode = "HOLD-GATE-001", CargoId = cargo.Id,
                HoldReason = "Quality review", Status = "Active"
            });
        }

        await db.SaveChangesAsync();
        var service = new InboundService(db);
        var request = new PutawayInboundReceiptRequest(new[]
        {
            new InboundPutawayLineRequest(cargo.Id, location.Id, 5, "inspection gate test")
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PutawayReceiptAsync(receipt.Id, request, null, CancellationToken.None));

        Assert.Equal("Pending", (await db.InboundReceipts.SingleAsync(x => x.Id == receipt.Id)).Status);
        Assert.Empty(await db.InventoryBalances.ToListAsync());
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }




    [Theory]
    [InlineData("ReinspectionDoesNotAccumulate")]
    [InlineData("PendingReinspectionInvalidatesOldCount")]
    [InlineData("HistoricalDiscrepancyStillBlocks")]
    public async Task PutawayUsesLatestPhysicalInspectionAndPreservesInspectionHistory(string scenario)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = $"CUS-RECOUNT-{scenario}", CompanyName = "Recount customer" };
        var shipment = new Shipment { ShipmentCode = $"SHIP-RECOUNT-{scenario}", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = $"CONT-RECOUNT-{scenario}", ContainerType = "20GP" };
        var warehouse = new Warehouse { WarehouseCode = $"WH-RECOUNT-{scenario}", WarehouseName = "Recount warehouse" };
        var zone = new WarehouseZone { WarehouseId = warehouse.Id, ZoneCode = "Z1", ZoneName = "Zone 1" };
        var location = new WarehouseLocation { ZoneId = zone.Id, LocationCode = "A-01", MaxWeight = 1000, MaxVolume = 1000 };
        var cargo = new Cargo
        {
            CargoCode = $"CARGO-RECOUNT-{scenario}", ShipmentId = shipment.Id, CargoName = "Recount cargo",
            Quantity = 10, Unit = "PCS", GrossWeight = 10, Volume = 1
        };
        var receipt = new InboundReceipt
        {
            ReceiptCode = $"RCV-RECOUNT-{scenario}", ShipmentId = shipment.Id, ContainerId = container.Id,
            ReceivedAt = DateTime.UtcNow, Status = "Pending"
        };
        var oldInspection = new CargoInspection
        {
            InspectionCode = $"INSP-OLD-{scenario}", CargoId = cargo.Id, InboundReceiptId = receipt.Id,
            InspectionType = "Inbound", ExpectedQuantity = 10, ActualQuantity = 10,
            Condition = "Good", Status = "Completed", InspectedAt = DateTime.UtcNow.AddMinutes(-10)
        };
        var latestInspection = new CargoInspection
        {
            InspectionCode = $"INSP-NEW-{scenario}", CargoId = cargo.Id, InboundReceiptId = receipt.Id,
            InspectionType = "Inbound", ExpectedQuantity = 10,
            ActualQuantity = scenario == "ReinspectionDoesNotAccumulate" ? 4 : 10,
            Condition = "Good",
            Status = scenario == "PendingReinspectionInvalidatesOldCount" ? "Pending" : "Completed",
            InspectedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, container, warehouse, zone, location, cargo, receipt,
            oldInspection, latestInspection);
        if (scenario == "HistoricalDiscrepancyStillBlocks")
        {
            db.CargoDiscrepancies.Add(new CargoDiscrepancy
            {
                DiscrepancyCode = "DISC-RECOUNT-001", CargoInspectionId = oldInspection.Id, CargoId = cargo.Id,
                DiscrepancyType = "Quantity", ExpectedQuantity = 10, ActualQuantity = 9,
                Description = "Historical discrepancy remains open", Severity = "High", Status = "Open"
            });
        }
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        var request = new PutawayInboundReceiptRequest(new[]
        {
            new InboundPutawayLineRequest(cargo.Id, location.Id, 5, "re-inspection regression test")
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PutawayReceiptAsync(receipt.Id, request, null, CancellationToken.None));

        Assert.Equal("Pending", (await db.InboundReceipts.SingleAsync(x => x.Id == receipt.Id)).Status);
        Assert.Empty(await db.InventoryBalances.ToListAsync());
        Assert.Empty(await db.InventoryMovements.ToListAsync());
    }


    [Fact]
    public async Task ReceiptReconciliationComparesInspectionAgainstDeclaredCargoAndLinksOpenDiscrepancy()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-REC-DECL", CompanyName = "Declared quantity customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-REC-DECL", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = "CONT-REC-DECL", ContainerType = "20GP" };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-REC-DECL", ShipmentId = shipment.Id, CargoName = "Declared quantity cargo",
            Quantity = 12, Unit = "PCS"
        };
        var receipt = new InboundReceipt
        {
            ReceiptCode = "RCV-REC-DECL", ShipmentId = shipment.Id, ContainerId = container.Id, Status = "Pending"
        };
        var inspection = new CargoInspection
        {
            InspectionCode = "INSP-REC-DECL", CargoId = cargo.Id, InboundReceiptId = receipt.Id,
            ExpectedQuantity = 10, ActualQuantity = 11, Status = "Completed", InspectedAt = DateTime.UtcNow
        };
        var discrepancy = new CargoDiscrepancy
        {
            DiscrepancyCode = "DISC-REC-DECL", CargoInspectionId = inspection.Id, CargoId = cargo.Id,
            DiscrepancyType = "Quantity", ExpectedQuantity = 12, ActualQuantity = 11,
            Description = "One unit short against declared cargo quantity", Severity = "Medium", Status = "Open"
        };
        db.AddRange(customer, shipment, container, cargo, receipt, inspection, discrepancy);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        var result = await service.GetReceiptReconciliationAsync(receipt.Id, CancellationToken.None);

        Assert.NotNull(result);
        var line = Assert.Single(result.Lines);
        Assert.Equal(12m, line.DeclaredQuantity);
        Assert.Equal(10m, line.InspectedExpectedQuantity);
        Assert.Equal(11m, line.ActualQuantity);
        Assert.Equal(-1m, line.VarianceQuantity);
        Assert.Equal("Shortage", line.ReconciliationStatus);
        Assert.Equal("Open", line.DiscrepancyStatus);
        Assert.Equal("DISC-REC-DECL", line.DiscrepancyCode);
        Assert.Equal(0, await db.InventoryBalances.CountAsync());
        Assert.Equal(0, await db.InventoryMovements.CountAsync());
    }


    [Fact]
    public async Task ReceiptReconciliationOnlyIncludesCargoInspectedOnThatReceipt()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-MULTI-REC", CompanyName = "Multi receipt customer" };
        var shipment = new Shipment { ShipmentCode = "SHIP-MULTI-REC", CustomerId = customer.Id, CargoType = "LCL" };
        var container = new Container { ContainerNumber = "CONT-MULTI-REC", ContainerType = "20GP" };
        var cargoA = new Cargo
        {
            CargoCode = "CARGO-MULTI-A", ShipmentId = shipment.Id, CargoName = "First receipt cargo",
            Quantity = 10, Unit = "PCS"
        };
        var cargoB = new Cargo
        {
            CargoCode = "CARGO-MULTI-B", ShipmentId = shipment.Id, CargoName = "Second receipt cargo",
            Quantity = 20, Unit = "PCS"
        };
        var receiptA = new InboundReceipt
        {
            ReceiptCode = "RCV-MULTI-A", ShipmentId = shipment.Id, ContainerId = container.Id,
            Status = "Pending"
        };
        var receiptB = new InboundReceipt
        {
            ReceiptCode = "RCV-MULTI-B", ShipmentId = shipment.Id, ContainerId = container.Id,
            Status = "Pending"
        };
        var inspectionA = new CargoInspection
        {
            InspectionCode = "INSP-MULTI-A", CargoId = cargoA.Id, InboundReceiptId = receiptA.Id,
            ExpectedQuantity = 10, ActualQuantity = 9, Status = "Completed", InspectedAt = DateTime.UtcNow
        };
        var inspectionB = new CargoInspection
        {
            InspectionCode = "INSP-MULTI-B", CargoId = cargoB.Id, InboundReceiptId = receiptB.Id,
            ExpectedQuantity = 20, ActualQuantity = 20, Status = "Completed", InspectedAt = DateTime.UtcNow
        };
        db.AddRange(customer, shipment, container, cargoA, cargoB, receiptA, receiptB, inspectionA, inspectionB);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        var resultA = await service.GetReceiptReconciliationAsync(receiptA.Id, CancellationToken.None);
        var resultB = await service.GetReceiptReconciliationAsync(receiptB.Id, CancellationToken.None);

        Assert.NotNull(resultA);
        var lineA = Assert.Single(resultA.Lines);
        Assert.Equal(cargoA.CargoCode, lineA.CargoCode);
        Assert.Equal(10m, lineA.DeclaredQuantity);
        Assert.Equal(9m, lineA.ActualQuantity);

        Assert.NotNull(resultB);
        var lineB = Assert.Single(resultB.Lines);
        Assert.Equal(cargoB.CargoCode, lineB.CargoCode);
        Assert.Equal(20m, lineB.DeclaredQuantity);
        Assert.Equal(20m, lineB.ActualQuantity);
    }


    [Fact]
    public async Task CargoTraceabilityReturnsOnlyLinkedReceiptsAndChronologicalHistory()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-TRACE-001", CompanyName = "Trace customer" };
        var shipment = new Shipment
        {
            ShipmentCode = "SHIP-TRACE-001",
            CustomerId = customer.Id,
            CargoType = "LCL"
        };
        var container = new Container { ContainerNumber = "CONT-TRACE-001", ContainerType = "20GP" };
        var cargo = new Cargo
        {
            CargoCode = "CARGO-TRACE-001",
            ShipmentId = shipment.Id,
            CargoName = "Trace cargo",
            Quantity = 12,
            Unit = "PCS",
            GrossWeight = 24,
            Volume = 2
        };
        var earlierReceipt = new InboundReceipt
        {
            ReceiptCode = "RCV-TRACE-001",
            ShipmentId = shipment.Id,
            ContainerId = container.Id,
            ReceivedAt = DateTime.UtcNow.AddDays(-2)
        };
        var laterReceipt = new InboundReceipt
        {
            ReceiptCode = "RCV-TRACE-002",
            ShipmentId = shipment.Id,
            ContainerId = container.Id,
            ReceivedAt = DateTime.UtcNow.AddDays(-1)
        };
        var bill = new BillOfLading
        {
            BLNumber = "BL-TRACE-001",
            ShipmentId = shipment.Id,
            Shipper = "Trace shipper"
        };
        var earlierInspection = new CargoInspection
        {
            InspectionCode = "INSP-TRACE-001",
            CargoId = cargo.Id,
            InboundReceiptId = earlierReceipt.Id,
            ExpectedQuantity = 6,
            ActualQuantity = 6,
            Status = "Completed",
            InspectedAt = DateTime.UtcNow.AddDays(-2)
        };
        var laterInspection = new CargoInspection
        {
            InspectionCode = "INSP-TRACE-002",
            CargoId = cargo.Id,
            InboundReceiptId = laterReceipt.Id,
            ExpectedQuantity = 6,
            ActualQuantity = 5,
            Status = "Completed",
            InspectedAt = DateTime.UtcNow.AddDays(-1)
        };
        var discrepancy = new CargoDiscrepancy
        {
            DiscrepancyCode = "DISC-TRACE-001",
            CargoInspectionId = laterInspection.Id,
            CargoId = cargo.Id,
            DiscrepancyType = "Quantity",
            ExpectedQuantity = 6,
            ActualQuantity = 5,
            Description = "One unit short",
            Severity = "Medium",
            Status = "Resolved",
            ResolvedAt = DateTime.UtcNow
        };
        var hold = new CargoHold
        {
            HoldCode = "HOLD-TRACE-001",
            CargoId = cargo.Id,
            HoldReason = "Quantity review",
            Status = "Released",
            HeldAt = DateTime.UtcNow.AddDays(-1),
            ReleasedAt = DateTime.UtcNow
        };
        var earlierMovement = new InventoryMovement
        {
            CargoId = cargo.Id,
            MovementType = "IN",
            Quantity = 6,
            ReferenceCode = earlierReceipt.ReceiptCode,
            MovementDate = DateTime.UtcNow.AddHours(-2)
        };
        var laterMovement = new InventoryMovement
        {
            CargoId = cargo.Id,
            MovementType = "MOVE",
            Quantity = 6,
            ReferenceCode = "MOVE-TRACE-001",
            MovementDate = DateTime.UtcNow.AddHours(-1)
        };

        db.AddRange(customer, shipment, container, cargo, earlierReceipt, laterReceipt, bill,
            earlierInspection, laterInspection, discrepancy, hold, earlierMovement, laterMovement);
        await db.SaveChangesAsync();

        var service = new InboundService(db);
        var result = await service.GetCargoTraceabilityAsync(" CARGO-TRACE-001 ", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("SHIP-TRACE-001", result.Shipment.ShipmentCode);
        Assert.Equal("BL-TRACE-001", Assert.Single(result.BillsOfLading).BLNumber);
        Assert.Equal(new[] { "RCV-TRACE-001", "RCV-TRACE-002" },
            result.Receipts.Select(x => x.ReceiptCode).ToArray());
        Assert.All(result.Receipts, x => Assert.Equal("CONT-TRACE-001", x.ContainerNumber));
        Assert.Equal(new[] { "INSP-TRACE-001", "INSP-TRACE-002" },
            result.Inspections.Select(x => x.InspectionCode).ToArray());
        Assert.Equal("DISC-TRACE-001", Assert.Single(result.Discrepancies).DiscrepancyCode);
        Assert.Equal("Released", Assert.Single(result.Holds).Status);
        Assert.Equal(new[] { "RCV-TRACE-001", "MOVE-TRACE-001" },
            result.Movements.Select(x => x.ReferenceCode).ToArray());

        Assert.Null(await service.GetCargoTraceabilityAsync("CARGO-DOES-NOT-EXIST", CancellationToken.None));
    }

}
