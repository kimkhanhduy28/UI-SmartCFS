using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.Identity;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Domain.Entities.Inspection;
using UI.SmartCFS.Domain.Entities.Outbound;
using UI.SmartCFS.Domain.Entities.Documents;
using UI.SmartCFS.Domain.Entities.Billing;
using UI.SmartCFS.Domain.Entities.AI;
using UI.SmartCFS.Domain.Entities.Audit;

namespace UI.SmartCFS.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }


    // Identity
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    // Master Data
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<WarehouseZone> WarehouseZones => Set<WarehouseZone>();
    public DbSet<WarehouseLocation> WarehouseLocations => Set<WarehouseLocation>();

    // Inbound
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<Container> Containers => Set<Container>();
    public DbSet<BillOfLading> BillOfLadings => Set<BillOfLading>();
    public DbSet<InboundReceipt> InboundReceipts => Set<InboundReceipt>();
    public DbSet<Cargo> Cargoes => Set<Cargo>();

    // Inventory
    public DbSet<InventoryBalance> InventoryBalances => Set<InventoryBalance>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<InventoryCount> InventoryCounts => Set<InventoryCount>();
    public DbSet<InventoryCountDetail> InventoryCountDetails => Set<InventoryCountDetail>();

    // Inspection
    public DbSet<CargoInspection> CargoInspections => Set<CargoInspection>();
    public DbSet<CargoDiscrepancy> CargoDiscrepancies => Set<CargoDiscrepancy>();
    public DbSet<CargoHold> CargoHolds => Set<CargoHold>();

    // Outbound
    public DbSet<OutboundOrder> OutboundOrders => Set<OutboundOrder>();
    public DbSet<OutboundOrderDetail> OutboundOrderDetails => Set<OutboundOrderDetail>();
    public DbSet<PickingTask> PickingTasks => Set<PickingTask>();
    public DbSet<OutboundInspection> OutboundInspections => Set<OutboundInspection>();
    public DbSet<CargoHandover> CargoHandovers => Set<CargoHandover>();
    public DbSet<CargoReleaseCheck> CargoReleaseChecks => Set<CargoReleaseCheck>();

    // Documents
    public DbSet<CargoDocument> CargoDocuments => Set<CargoDocument>();
    public DbSet<DocumentVerification> DocumentVerifications => Set<DocumentVerification>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();

    // Billing
    public DbSet<ServiceType> ServiceTypes => Set<ServiceType>();
    public DbSet<ServiceRate> ServiceRates => Set<ServiceRate>();
    public DbSet<ServiceCharge> ServiceCharges => Set<ServiceCharge>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceDetail> InvoiceDetails => Set<InvoiceDetail>();
    public DbSet<Payment> Payments => Set<Payment>();

    // AI
    public DbSet<AIRequest> AIRequests => Set<AIRequest>();
    public DbSet<AIResult> AIResults => Set<AIResult>();
    public DbSet<AIAlert> AIAlerts => Set<AIAlert>();

    // Audit
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User - Role
        modelBuilder.Entity<UserRole>()
            .HasKey(x => new { x.UserId, x.RoleId });

        // Role - Permission
        modelBuilder.Entity<RolePermission>()
            .HasKey(x => new { x.RoleId, x.PermissionId });

        // UserRole relationships
        modelBuilder.Entity<UserRole>()
            .HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<UserRole>()
            .HasOne(x => x.Role)
            .WithMany()
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        // RolePermission relationships
        modelBuilder.Entity<RolePermission>()
            .HasOne(x => x.Role)
            .WithMany()
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RolePermission>()
            .HasOne(x => x.Permission)
            .WithMany()
            .HasForeignKey(x => x.PermissionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Warehouse - WarehouseZone
        modelBuilder.Entity<WarehouseZone>()
            .HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // WarehouseZone - WarehouseLocation
        modelBuilder.Entity<WarehouseLocation>()
            .HasOne(x => x.Zone)
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);

        // Shipment - BillOfLading
        modelBuilder.Entity<BillOfLading>()
            .HasOne<Shipment>()
            .WithMany()
            .HasForeignKey(x => x.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Shipment - Cargo
        modelBuilder.Entity<Cargo>()
            .HasOne<Shipment>()
            .WithMany()
            .HasForeignKey(x => x.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Shipment - InboundReceipt
        modelBuilder.Entity<InboundReceipt>()
            .HasOne<Shipment>()
            .WithMany()
            .HasForeignKey(x => x.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Container - InboundReceipt
        modelBuilder.Entity<InboundReceipt>()
            .HasOne<Container>()
            .WithMany()
            .HasForeignKey(x => x.ContainerId)
            .OnDelete(DeleteBehavior.Restrict);

        // InventoryBalance - Cargo
        modelBuilder.Entity<InventoryBalance>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // InventoryBalance - WarehouseLocation
        modelBuilder.Entity<InventoryBalance>()
            .HasOne<WarehouseLocation>()
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Unique inventory balance per cargo and location
        modelBuilder.Entity<InventoryBalance>()
            .HasIndex(x => new { x.CargoId, x.LocationId })
            .IsUnique();

        // InventoryMovement - Cargo
        modelBuilder.Entity<InventoryMovement>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // InventoryMovement - FromLocation
        modelBuilder.Entity<InventoryMovement>()
            .HasOne<WarehouseLocation>()
            .WithMany()
            .HasForeignKey(x => x.FromLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        // InventoryMovement - ToLocation
        modelBuilder.Entity<InventoryMovement>()
            .HasOne<WarehouseLocation>()
            .WithMany()
            .HasForeignKey(x => x.ToLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Inventory count identifiers and lines must be unique at the database boundary.
        modelBuilder.Entity<InventoryCount>()
            .Property(x => x.CountCode)
            .HasMaxLength(50);

        modelBuilder.Entity<InventoryCount>()
            .HasIndex(x => x.CountCode)
            .IsUnique();

        modelBuilder.Entity<InventoryCountDetail>()
            .HasIndex(x => new { x.InventoryCountId, x.CargoId, x.LocationId })
            .IsUnique();

        // InventoryCount - Warehouse
        modelBuilder.Entity<InventoryCount>()
            .HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // InventoryCount - WarehouseLocation
        modelBuilder.Entity<InventoryCount>()
            .HasOne<WarehouseLocation>()
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);

        // InventoryCountDetail - InventoryCount
        modelBuilder.Entity<InventoryCountDetail>()
            .HasOne<InventoryCount>()
            .WithMany()
            .HasForeignKey(x => x.InventoryCountId)
            .OnDelete(DeleteBehavior.Cascade);

        // InventoryCountDetail - Cargo
        modelBuilder.Entity<InventoryCountDetail>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // InventoryCountDetail - WarehouseLocation
        modelBuilder.Entity<InventoryCountDetail>()
            .HasOne<WarehouseLocation>()
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoInspection - Cargo
        modelBuilder.Entity<CargoInspection>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoInspection - InboundReceipt
        modelBuilder.Entity<CargoInspection>()
            .HasOne<InboundReceipt>()
            .WithMany()
            .HasForeignKey(x => x.InboundReceiptId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoDiscrepancy - CargoInspection
        modelBuilder.Entity<CargoDiscrepancy>()
            .HasOne<CargoInspection>()
            .WithMany()
            .HasForeignKey(x => x.CargoInspectionId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoDiscrepancy - Cargo
        modelBuilder.Entity<CargoDiscrepancy>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoHold - Cargo
        modelBuilder.Entity<CargoHold>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoHold - CargoDiscrepancy
        modelBuilder.Entity<CargoHold>()
            .HasOne<CargoDiscrepancy>()
            .WithMany()
            .HasForeignKey(x => x.CargoDiscrepancyId)
            .OnDelete(DeleteBehavior.Restrict);

        // OutboundOrder - Customer
        modelBuilder.Entity<OutboundOrder>()
            .HasOne<Customer>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // OutboundOrderDetail - OutboundOrder
        modelBuilder.Entity<OutboundOrderDetail>()
            .HasOne<OutboundOrder>()
            .WithMany()
            .HasForeignKey(x => x.OutboundOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // OutboundOrderDetail - Cargo
        modelBuilder.Entity<OutboundOrderDetail>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // PickingTask - OutboundOrder
        modelBuilder.Entity<PickingTask>()
            .HasOne<OutboundOrder>()
            .WithMany()
            .HasForeignKey(x => x.OutboundOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // PickingTask - Cargo
        modelBuilder.Entity<PickingTask>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // PickingTask - WarehouseLocation
        modelBuilder.Entity<PickingTask>()
            .HasOne<WarehouseLocation>()
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);

        // OutboundInspection - OutboundOrder
        modelBuilder.Entity<OutboundInspection>()
            .HasOne<OutboundOrder>()
            .WithMany()
            .HasForeignKey(x => x.OutboundOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // OutboundInspection - Cargo
        modelBuilder.Entity<OutboundInspection>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoHandover - OutboundOrder
        modelBuilder.Entity<CargoHandover>()
            .HasOne<OutboundOrder>()
            .WithMany()
            .HasForeignKey(x => x.OutboundOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoReleaseCheck - OutboundOrder
        modelBuilder.Entity<CargoReleaseCheck>()
            .HasOne<OutboundOrder>()
            .WithMany()
            .HasForeignKey(x => x.OutboundOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoReleaseCheck - Cargo
        modelBuilder.Entity<CargoReleaseCheck>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoDocument - Shipment
        modelBuilder.Entity<CargoDocument>()
            .HasOne<Shipment>()
            .WithMany()
            .HasForeignKey(x => x.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoDocument - Cargo
        modelBuilder.Entity<CargoDocument>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // CargoDocument - OutboundOrder
        modelBuilder.Entity<CargoDocument>()
            .HasOne<OutboundOrder>()
            .WithMany()
            .HasForeignKey(x => x.OutboundOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // DocumentVerification - CargoDocument
        modelBuilder.Entity<DocumentVerification>()
            .HasOne<CargoDocument>()
            .WithMany()
            .HasForeignKey(x => x.CargoDocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        // DocumentVersion - CargoDocument
        modelBuilder.Entity<DocumentVersion>()
            .HasOne<CargoDocument>()
            .WithMany()
            .HasForeignKey(x => x.CargoDocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        // ServiceRate - ServiceType
        modelBuilder.Entity<ServiceRate>()
            .HasOne<ServiceType>()
            .WithMany()
            .HasForeignKey(x => x.ServiceTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // ServiceCharge - ServiceType
        modelBuilder.Entity<ServiceCharge>()
            .HasOne<ServiceType>()
            .WithMany()
            .HasForeignKey(x => x.ServiceTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // ServiceCharge - Customer
        modelBuilder.Entity<ServiceCharge>()
            .HasOne<Customer>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // ServiceCharge - Shipment
        modelBuilder.Entity<ServiceCharge>()
            .HasOne<Shipment>()
            .WithMany()
            .HasForeignKey(x => x.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // ServiceCharge - OutboundOrder
        modelBuilder.Entity<ServiceCharge>()
            .HasOne<OutboundOrder>()
            .WithMany()
            .HasForeignKey(x => x.OutboundOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // Invoice - Customer
        modelBuilder.Entity<Invoice>()
            .HasOne<Customer>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // InvoiceDetail - Invoice
        modelBuilder.Entity<InvoiceDetail>()
            .HasOne<Invoice>()
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        // InvoiceDetail - ServiceCharge
        modelBuilder.Entity<InvoiceDetail>()
            .HasOne<ServiceCharge>()
            .WithMany()
            .HasForeignKey(x => x.ServiceChargeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Payment - Invoice
        modelBuilder.Entity<Payment>()
            .HasOne<Invoice>()
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        // AIResult - AIRequest
        modelBuilder.Entity<AIResult>()
            .HasOne<AIRequest>()
            .WithMany()
            .HasForeignKey(x => x.AIRequestId)
            .OnDelete(DeleteBehavior.Cascade);

        // AIAlert - AIRequest
        modelBuilder.Entity<AIAlert>()
            .HasOne<AIRequest>()
            .WithMany()
            .HasForeignKey(x => x.AIRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        // AIAlert - Cargo
        modelBuilder.Entity<AIAlert>()
            .HasOne<Cargo>()
            .WithMany()
            .HasForeignKey(x => x.RelatedCargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // AIAlert - Warehouse
        modelBuilder.Entity<AIAlert>()
            .HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(x => x.RelatedWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // AIAlert - AssignedTo
        modelBuilder.Entity<AIAlert>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AssignedTo)
            .OnDelete(DeleteBehavior.Restrict);

        // AIAlert - ResolvedBy
        modelBuilder.Entity<AIAlert>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ResolvedBy)
            .OnDelete(DeleteBehavior.Restrict);

        // AuditLog - User
        modelBuilder.Entity<AuditLog>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Ignore computed properties
        modelBuilder.Entity<InventoryBalance>()
            .Ignore(x => x.QuantityAvailable);

        modelBuilder.Entity<InventoryCountDetail>()
            .Ignore(x => x.Difference);

        modelBuilder.Entity<CargoReleaseCheck>()
            .Ignore(x => x.IsReleased);

        modelBuilder.Entity<Invoice>()
            .Ignore(x => x.OutstandingAmount);

        // Master Data - Unique indexes
        modelBuilder.Entity<Customer>()
            .HasIndex(x => x.CustomerCode)
            .IsUnique();

        modelBuilder.Entity<Warehouse>()
            .HasIndex(x => x.WarehouseCode)
            .IsUnique();

        modelBuilder.Entity<WarehouseZone>()
            .HasIndex(x => new { x.WarehouseId, x.ZoneCode })
            .IsUnique();

        modelBuilder.Entity<WarehouseLocation>()
            .HasIndex(x => new { x.ZoneId, x.LocationCode })
            .IsUnique();

        // Inbound - Unique indexes
        modelBuilder.Entity<Shipment>()
            .HasIndex(x => x.ShipmentCode)
            .IsUnique();

        modelBuilder.Entity<Container>()
            .HasIndex(x => x.ContainerNumber)
            .IsUnique();

        modelBuilder.Entity<BillOfLading>()
            .HasIndex(x => x.BLNumber)
            .IsUnique();

        modelBuilder.Entity<InboundReceipt>()
            .HasIndex(x => x.ReceiptCode)
            .IsUnique();

        modelBuilder.Entity<Cargo>()
            .HasIndex(x => x.CargoCode)
            .IsUnique();

        // Inspection - Unique indexes
        modelBuilder.Entity<CargoInspection>()
            .HasIndex(x => x.InspectionCode)
            .IsUnique();

        modelBuilder.Entity<CargoDiscrepancy>()
            .HasIndex(x => x.DiscrepancyCode)
            .IsUnique();

        modelBuilder.Entity<CargoHold>()
            .HasIndex(x => x.HoldCode)
            .IsUnique();

        // Outbound - Unique indexes
        modelBuilder.Entity<OutboundOrder>()
            .HasIndex(x => x.OrderCode)
            .IsUnique();

        modelBuilder.Entity<PickingTask>()
            .HasIndex(x => x.TaskCode)
            .IsUnique();

        modelBuilder.Entity<OutboundInspection>()
            .HasIndex(x => x.InspectionCode)
            .IsUnique();

        modelBuilder.Entity<CargoHandover>()
            .HasIndex(x => x.HandoverCode)
            .IsUnique();

        // An outbound order can have only one completed handover record.
        modelBuilder.Entity<CargoHandover>()
            .HasIndex(x => x.OutboundOrderId)
            .HasDatabaseName("UX_CargoHandovers_OutboundOrderId")
            .IsUnique();

        modelBuilder.Entity<CargoReleaseCheck>()
            .HasIndex(x => x.CheckCode)
            .IsUnique();

        // Billing - Unique indexes
        modelBuilder.Entity<ServiceType>()
            .HasIndex(x => x.ServiceCode)
            .IsUnique();

        modelBuilder.Entity<ServiceRate>()
            .HasIndex(x => x.RateCode)
            .IsUnique();

        modelBuilder.Entity<ServiceCharge>()
            .HasIndex(x => x.ChargeCode)
            .IsUnique();

        modelBuilder.Entity<Invoice>()
            .HasIndex(x => x.InvoiceNumber)
            .IsUnique();

        modelBuilder.Entity<Payment>()
            .HasIndex(x => x.PaymentCode)
            .IsUnique();

        modelBuilder.Entity<Payment>()
            .Property(x => x.TransactionReference)
            .HasMaxLength(100);

        modelBuilder.Entity<Payment>()
            .HasIndex(x => x.TransactionReference)
            .IsUnique();

        // A service charge can be billed on only one invoice.
        modelBuilder.Entity<InvoiceDetail>()
            .HasIndex(x => x.ServiceChargeId)
            .HasDatabaseName("UX_InvoiceDetails_ServiceChargeId")
            .IsUnique();

        // Documents - Unique indexes
        modelBuilder.Entity<CargoDocument>()
            .HasIndex(x => x.DocumentCode)
            .IsUnique();

        modelBuilder.Entity<DocumentVerification>()
            .HasIndex(x => x.VerificationCode)
            .IsUnique();

        modelBuilder.Entity<DocumentVersion>()
            .HasIndex(x => new { x.CargoDocumentId, x.VersionNumber })
            .IsUnique();

        // AI - Unique indexes
        modelBuilder.Entity<AIRequest>()
            .HasIndex(x => x.RequestCode)
            .IsUnique();

        modelBuilder.Entity<AIAlert>()
            .HasIndex(x => x.AlertCode)
            .IsUnique();

        // Identity - Unique indexes
        modelBuilder.Entity<User>()
            .HasIndex(x => x.Username)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(x => x.Email)
            .IsUnique();

        modelBuilder.Entity<Role>()
            .HasIndex(x => x.Name)
            .IsUnique();

        modelBuilder.Entity<Permission>()
            .HasIndex(x => x.Code)
            .IsUnique();

        // Billing - Decimal precision
        modelBuilder.Entity<ServiceType>()
            .Property(x => x.DefaultUnitPrice)
            .HasPrecision(18, 2);

        modelBuilder.Entity<ServiceRate>()
            .Property(x => x.UnitPrice)
            .HasPrecision(18, 2);

        modelBuilder.Entity<ServiceCharge>()
            .Property(x => x.UnitPrice)
            .HasPrecision(18, 2);

        modelBuilder.Entity<ServiceCharge>()
            .Property(x => x.Subtotal)
            .HasPrecision(18, 2);

        modelBuilder.Entity<ServiceCharge>()
            .Property(x => x.TaxAmount)
            .HasPrecision(18, 2);

        modelBuilder.Entity<ServiceCharge>()
            .Property(x => x.TotalAmount)
            .HasPrecision(18, 2);

        // Invoice - Decimal precision
        modelBuilder.Entity<Invoice>()
            .Property(x => x.Subtotal)
            .HasPrecision(18, 2);

        modelBuilder.Entity<Invoice>()
            .Property(x => x.TaxAmount)
            .HasPrecision(18, 2);

        modelBuilder.Entity<Invoice>()
            .Property(x => x.TotalAmount)
            .HasPrecision(18, 2);

        modelBuilder.Entity<Invoice>()
            .Property(x => x.PaidAmount)
            .HasPrecision(18, 2);

        // InvoiceDetail - Decimal precision
        modelBuilder.Entity<InvoiceDetail>()
            .Property(x => x.UnitPrice)
            .HasPrecision(18, 2);

        modelBuilder.Entity<InvoiceDetail>()
            .Property(x => x.Subtotal)
            .HasPrecision(18, 2);

        modelBuilder.Entity<InvoiceDetail>()
            .Property(x => x.TaxAmount)
            .HasPrecision(18, 2);

        modelBuilder.Entity<InvoiceDetail>()
            .Property(x => x.TotalAmount)
            .HasPrecision(18, 2);

        // Payment - Decimal precision
        modelBuilder.Entity<Payment>()
            .Property(x => x.Amount)
            .HasPrecision(18, 2);

        // Inbound - Decimal precision
        modelBuilder.Entity<Cargo>()
            .Property(x => x.Quantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<Cargo>()
            .Property(x => x.GrossWeight)
            .HasPrecision(18, 3);

        modelBuilder.Entity<Cargo>()
            .Property(x => x.Volume)
            .HasPrecision(18, 3);

        // Inventory - Decimal precision
        modelBuilder.Entity<InventoryBalance>()
            .Property(x => x.QuantityOnHand)
            .HasPrecision(18, 3);

        modelBuilder.Entity<InventoryBalance>()
            .Property(x => x.QuantityReserved)
            .HasPrecision(18, 3);

        modelBuilder.Entity<InventoryMovement>()
            .Property(x => x.Quantity)
            .HasPrecision(18, 3);

        // Inspection - Decimal precision
        modelBuilder.Entity<CargoInspection>()
            .Property(x => x.ExpectedQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<CargoInspection>()
            .Property(x => x.ActualQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<CargoDiscrepancy>()
            .Property(x => x.ExpectedQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<CargoDiscrepancy>()
            .Property(x => x.ActualQuantity)
            .HasPrecision(18, 3);

        // Outbound - Decimal precision
        modelBuilder.Entity<OutboundOrderDetail>()
            .Property(x => x.RequestedQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<OutboundOrderDetail>()
            .Property(x => x.ApprovedQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<OutboundOrderDetail>()
            .Property(x => x.ReleasedQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<PickingTask>()
            .Property(x => x.RequestedQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<PickingTask>()
            .Property(x => x.PickedQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<OutboundInspection>()
            .Property(x => x.ExpectedQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<OutboundInspection>()
            .Property(x => x.ActualQuantity)
            .HasPrecision(18, 3);

        // Master Data - Decimal precision
        modelBuilder.Entity<Warehouse>()
            .Property(x => x.TotalArea)
            .HasPrecision(18, 3);

        modelBuilder.Entity<WarehouseLocation>()
            .Property(x => x.MaxWeight)
            .HasPrecision(18, 3);

        modelBuilder.Entity<WarehouseLocation>()
            .Property(x => x.MaxVolume)
            .HasPrecision(18, 3);

        // Inventory Count - Decimal precision
        modelBuilder.Entity<InventoryCountDetail>()
            .Property(x => x.SystemQuantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<InventoryCountDetail>()
            .Property(x => x.ActualQuantity)
            .HasPrecision(18, 3);

        // Billing - Quantity precision
        modelBuilder.Entity<ServiceCharge>()
            .Property(x => x.Quantity)
            .HasPrecision(18, 3);

        modelBuilder.Entity<InvoiceDetail>()
            .Property(x => x.Quantity)
            .HasPrecision(18, 3);


    }
}