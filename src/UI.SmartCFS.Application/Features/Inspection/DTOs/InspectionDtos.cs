namespace UI.SmartCFS.Application.Features.Inspection.DTOs;

public sealed record CargoInspectionDto(Guid Id, string InspectionCode, Guid CargoId, string CargoCode,
    Guid? InboundReceiptId, string InspectionType, decimal ExpectedQuantity, decimal ActualQuantity,
    string Condition, bool HasDamage, string? DamageDescription, string Status, Guid? InspectedBy,
    DateTime? InspectedAt, string? Notes);
public sealed record CreateCargoInspectionRequest(string InspectionCode, Guid CargoId, Guid? InboundReceiptId,
    string InspectionType, decimal ExpectedQuantity, decimal ActualQuantity, string Condition,
    bool HasDamage, string? DamageDescription, string? Notes);

public sealed record CargoDiscrepancyDto(Guid Id, string DiscrepancyCode, Guid CargoInspectionId,
    Guid CargoId, string CargoCode, string DiscrepancyType, decimal? ExpectedQuantity,
    decimal? ActualQuantity, string Description, string Severity, string Status,
    Guid? ReportedBy, Guid? ResolvedBy, DateTime? ResolvedAt, string? ResolutionNotes);
public sealed record CreateCargoDiscrepancyRequest(string DiscrepancyCode, Guid CargoInspectionId,
    string DiscrepancyType, decimal? ExpectedQuantity, decimal? ActualQuantity,
    string Description, string Severity);

public sealed record CargoHoldDto(Guid Id, string HoldCode, Guid CargoId, string CargoCode,
    Guid? CargoDiscrepancyId, string HoldReason, string Status, Guid? HeldBy, DateTime HeldAt,
    Guid? ReleasedBy, DateTime? ReleasedAt, string? ReleaseNotes, string? Notes);
public sealed record CreateCargoHoldRequest(string HoldCode, Guid CargoId, Guid? CargoDiscrepancyId,
    string HoldReason, string? Notes);
public sealed record ReleaseCargoHoldRequest(string ReleaseNotes);
