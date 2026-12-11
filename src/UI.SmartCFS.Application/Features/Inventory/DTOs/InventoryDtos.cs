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

public sealed record InventoryLocationCapacityDto(Guid LocationId, string LocationCode,
    string WarehouseCode, string WarehouseName, decimal QuantityOnHand, decimal QuantityReserved,
    decimal QuantityAvailable, decimal OccupiedWeight, decimal? MaxWeight, decimal? WeightUsagePercent,
    decimal OccupiedVolume, decimal? MaxVolume, decimal? VolumeUsagePercent);
public sealed record InventoryWarehouseSummaryDto(Guid WarehouseId, string WarehouseCode, string WarehouseName,
    int LocationCount, int OccupiedLocationCount, decimal QuantityOnHand, decimal QuantityReserved,
    decimal QuantityAvailable, decimal OccupiedWeight, decimal OccupiedVolume,
    IReadOnlyList<InventoryLocationCapacityDto> Locations);
public sealed record InventorySummaryDto(int LocationCount, int OccupiedLocationCount,
    decimal QuantityOnHand, decimal QuantityReserved, decimal QuantityAvailable,
    IReadOnlyList<InventoryWarehouseSummaryDto> Warehouses);
