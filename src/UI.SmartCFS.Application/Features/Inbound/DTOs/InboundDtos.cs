namespace UI.SmartCFS.Application.Features.Inbound.DTOs;

public sealed record ShipmentDto(Guid Id, string ShipmentCode, Guid CustomerId, string CustomerCode,
    string CustomerName, string? Description, string CargoType, string Status,
    DateTime? ExpectedArrival, DateTime? ActualArrival);
public sealed record CreateShipmentRequest(string ShipmentCode, Guid CustomerId, string? Description,
    string CargoType, DateTime? ExpectedArrival);
public sealed record UpdateShipmentRequest(string ShipmentCode, Guid CustomerId, string? Description,
    string CargoType, string Status, DateTime? ExpectedArrival, DateTime? ActualArrival);

public sealed record ContainerDto(Guid Id, string ContainerNumber, string ContainerType,
    decimal? MaxWeight, string? SealNumber, string Status, DateTime? ArrivalDate);
public sealed record CreateContainerRequest(string ContainerNumber, string ContainerType,
    decimal? MaxWeight, string? SealNumber, DateTime? ArrivalDate);
public sealed record UpdateContainerRequest(string ContainerNumber, string ContainerType,
    decimal? MaxWeight, string? SealNumber, string Status, DateTime? ArrivalDate);

public sealed record BillOfLadingDto(Guid Id, string BLNumber, Guid ShipmentId,
    string ShipmentCode, string? Shipper, string? Consignee, string? NotifyParty,
    string? PortOfLoading, string? PortOfDischarge, DateTime? IssueDate);
public sealed record CreateBillOfLadingRequest(string BLNumber, Guid ShipmentId, string? Shipper,
    string? Consignee, string? NotifyParty, string? PortOfLoading, string? PortOfDischarge, DateTime? IssueDate);
public sealed record UpdateBillOfLadingRequest(string BLNumber, Guid ShipmentId, string? Shipper,
    string? Consignee, string? NotifyParty, string? PortOfLoading, string? PortOfDischarge, DateTime? IssueDate);

public sealed record InboundReceiptDto(Guid Id, string ReceiptCode, Guid ShipmentId, string ShipmentCode,
    Guid ContainerId, string ContainerNumber, DateTime ReceivedAt, Guid? ReceivedBy, string Status, string? Notes);
public sealed record CreateInboundReceiptRequest(string ReceiptCode, Guid ShipmentId, Guid ContainerId,
    DateTime ReceivedAt, string? Notes);
public sealed record UpdateInboundReceiptRequest(string ReceiptCode, Guid ShipmentId, Guid ContainerId,
    DateTime ReceivedAt, string Status, string? Notes);

public sealed record CargoDto(Guid Id, string CargoCode, Guid ShipmentId, string ShipmentCode,
    string CargoName, string? HSCode, string? Description, decimal Quantity, string Unit,
    decimal? GrossWeight, decimal? Volume);
public sealed record CreateCargoRequest(string CargoCode, Guid ShipmentId, string CargoName,
    string? HSCode, string? Description, decimal Quantity, string Unit, decimal? GrossWeight, decimal? Volume);
public sealed record UpdateCargoRequest(string CargoCode, Guid ShipmentId, string CargoName,
    string? HSCode, string? Description, decimal Quantity, string Unit, decimal? GrossWeight, decimal? Volume);

public sealed record InboundPutawayLineRequest(Guid CargoId, Guid LocationId, decimal Quantity, string? Notes);
public sealed record PutawayInboundReceiptRequest(IReadOnlyList<InboundPutawayLineRequest> Lines);

public sealed record InboundReceiptReconciliationLineDto(Guid CargoId, string CargoCode, string CargoName,
    decimal DeclaredQuantity, decimal? InspectedExpectedQuantity, decimal? ActualQuantity,
    decimal PutawayQuantity, decimal RemainingQuantity, decimal? VarianceQuantity,
    string ReconciliationStatus, string? DiscrepancyStatus, string? DiscrepancyCode);
public sealed record InboundReceiptReconciliationDto(Guid ReceiptId, string ReceiptCode, string ReceiptStatus,
    DateTime GeneratedAt, IReadOnlyList<InboundReceiptReconciliationLineDto> Lines);


public sealed record CargoTraceabilityDto(
    CargoDto Cargo,
    ShipmentDto Shipment,
    IReadOnlyList<BillOfLadingDto> BillsOfLading,
    IReadOnlyList<InboundReceiptDto> Receipts,
    IReadOnlyList<CargoTraceInspectionDto> Inspections,
    IReadOnlyList<CargoTraceDiscrepancyDto> Discrepancies,
    IReadOnlyList<CargoTraceHoldDto> Holds,
    IReadOnlyList<CargoTraceBalanceDto> InventoryBalances,
    IReadOnlyList<CargoTraceMovementDto> Movements);
public sealed record CargoTraceInspectionDto(Guid Id, string InspectionCode, Guid? InboundReceiptId,
    string InspectionType, decimal ExpectedQuantity, decimal ActualQuantity, string Condition,
    bool HasDamage, string? DamageDescription, string Status, DateTime? InspectedAt, string? Notes);
public sealed record CargoTraceDiscrepancyDto(Guid Id, string DiscrepancyCode, Guid CargoInspectionId,
    string DiscrepancyType, decimal? ExpectedQuantity, decimal? ActualQuantity, string Description,
    string Severity, string Status, DateTime CreatedAt, DateTime? ResolvedAt, string? ResolutionNotes);
public sealed record CargoTraceHoldDto(Guid Id, string HoldCode, string HoldReason, string Status,
    DateTime HeldAt, DateTime? ReleasedAt, string? ReleaseNotes);
public sealed record CargoTraceBalanceDto(Guid LocationId, string LocationCode, decimal QuantityOnHand,
    decimal QuantityReserved, decimal QuantityAvailable, string Status, DateTime LastUpdatedAt);
public sealed record CargoTraceMovementDto(Guid Id, string MovementType, decimal Quantity,
    Guid? FromLocationId, string? FromLocationCode, Guid? ToLocationId, string? ToLocationCode,
    string? ReferenceCode, string? Notes, DateTime MovementDate);
