namespace UI.SmartCFS.Application.Features.Outbound.DTOs;

public sealed record OutboundOrderLineRequest(Guid CargoId, decimal RequestedQuantity, string Unit, string? Notes);
public sealed record CreateOutboundOrderRequest(string OrderCode, Guid CustomerId, string? ReferenceNumber,
    DateTime RequestedDate, DateTime? PlannedReleaseDate, string? Notes, IReadOnlyList<OutboundOrderLineRequest> Lines);
public sealed record OutboundOrderLineDto(Guid Id, Guid CargoId, string CargoCode, string CargoName,
    decimal RequestedQuantity, decimal ApprovedQuantity, decimal ReleasedQuantity, string Unit, string? Notes);
public sealed record OutboundOrderDto(Guid Id, string OrderCode, Guid CustomerId, string CustomerName,
    string? ReferenceNumber, DateTime RequestedDate, DateTime? PlannedReleaseDate, DateTime? ActualReleaseDate,
    string Status, string? Notes, IReadOnlyList<OutboundOrderLineDto> Lines, DateTime CreatedAt);
public sealed record CreatePickingTaskRequest(string TaskCode, Guid OutboundOrderId, Guid CargoId,
    Guid LocationId, decimal RequestedQuantity, Guid? AssignedTo, string? Notes);
public sealed record CompletePickingTaskRequest(decimal PickedQuantity, string? Notes);
public sealed record PickingTaskDto(Guid Id, string TaskCode, Guid OutboundOrderId, Guid CargoId,
    string CargoCode, Guid LocationId, string LocationCode, decimal RequestedQuantity,
    decimal PickedQuantity, string Status, Guid? AssignedTo, Guid? CompletedBy,
    DateTime? StartedAt, DateTime? CompletedAt, string? Notes);
public sealed record CreateOutboundInspectionRequest(string InspectionCode, Guid OutboundOrderId,
    Guid CargoId, decimal ExpectedQuantity, decimal ActualQuantity, string Condition, bool IsPassed, string? Notes);
public sealed record OutboundInspectionDto(Guid Id, string InspectionCode, Guid OutboundOrderId,
    Guid CargoId, string CargoCode, decimal ExpectedQuantity, decimal ActualQuantity,
    string Condition, bool IsPassed, string Status, Guid? InspectedBy, DateTime? InspectedAt, string? Notes);
public sealed record CreateReleaseCheckRequest(string CheckCode, Guid OutboundOrderId, Guid CargoId,
    bool CustomsCleared, bool DocumentsVerified, bool PaymentCompleted, string? Notes);
public sealed record ReleaseCheckDto(Guid Id, string CheckCode, Guid OutboundOrderId, Guid CargoId,
    string CargoCode, bool CustomsCleared, bool DocumentsVerified, bool PaymentCompleted,
    bool CargoNotOnHold, bool IsReleased, string Status, Guid? CheckedBy, DateTime? CheckedAt, string? Notes);
public sealed record CreateCargoHandoverRequest(string HandoverCode, Guid OutboundOrderId,
    string RecipientName, string? RecipientPhone, string? VehicleNumber, string? DriverName,
    string? SignatureReference, string? Notes);
public sealed record CargoHandoverDto(Guid Id, string HandoverCode, Guid OutboundOrderId,
    string RecipientName, string? RecipientPhone, string? VehicleNumber, string? DriverName,
    DateTime? HandoverDate, string Status, Guid? HandedOverBy, string? SignatureReference, string? Notes);
