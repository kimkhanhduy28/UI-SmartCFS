namespace UI.SmartCFS.Application.Features.Inventory.DTOs;

public sealed record InventoryCountLineRequest(Guid CargoId, Guid LocationId, decimal ActualQuantity, string? Notes);
public sealed record CreateInventoryCountRequest(string CountCode, Guid WarehouseId, Guid? LocationId, DateTime CountDate, string? Notes, IReadOnlyList<InventoryCountLineRequest> Lines);
public sealed record InventoryCountLineDto(Guid Id, Guid CargoId, string CargoCode, Guid LocationId, string LocationCode, decimal SystemQuantity, decimal ActualQuantity, decimal Difference, string? Notes);
public sealed record InventoryCountDto(Guid Id, string CountCode, Guid WarehouseId, string WarehouseName, Guid? LocationId, DateTime CountDate, string Status, Guid? CreatedBy, Guid? ApprovedBy, string? Notes, IReadOnlyList<InventoryCountLineDto> Lines);
