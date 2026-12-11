namespace UI.SmartCFS.Application.Features.Inventory.DTOs;

public sealed record InventoryBalanceDto(Guid Id, Guid CargoId, string CargoCode, string CargoName,
    Guid LocationId, string LocationCode, decimal QuantityOnHand, decimal QuantityReserved,
    decimal QuantityAvailable, string Status, DateTime LastUpdatedAt);
public sealed record InventoryMovementDto(Guid Id, Guid CargoId, string CargoCode,
    Guid? FromLocationId, string? FromLocationCode, Guid? ToLocationId, string? ToLocationCode,
    string MovementType, decimal Quantity, string? ReferenceCode, string? Notes,
    Guid? PerformedBy, DateTime MovementDate);
public sealed record CreateInventoryMovementRequest(Guid CargoId, Guid? FromLocationId,
    Guid? ToLocationId, string MovementType, decimal Quantity, string? ReferenceCode, string? Notes);
