using UI.SmartCFS.Application.Features.MasterData.DTOs;

namespace UI.SmartCFS.Application.Features.MasterData.Interfaces;

public interface IMasterDataService
{
    Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken cancellationToken);
    Task<CustomerDto> CreateCustomerAsync(CreateCustomerRequest request, CancellationToken cancellationToken);
    Task<CustomerDto?> UpdateCustomerAsync(Guid id, UpdateCustomerRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteCustomerAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<WarehouseDto>> GetWarehousesAsync(CancellationToken cancellationToken);
    Task<WarehouseDto> CreateWarehouseAsync(CreateWarehouseRequest request, CancellationToken cancellationToken);
    Task<WarehouseDto?> UpdateWarehouseAsync(Guid id, UpdateWarehouseRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteWarehouseAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<WarehouseZoneDto>> GetWarehouseZonesAsync(Guid? warehouseId, CancellationToken cancellationToken);
    Task<WarehouseZoneDto> CreateWarehouseZoneAsync(CreateWarehouseZoneRequest request, CancellationToken cancellationToken);
    Task<WarehouseZoneDto?> UpdateWarehouseZoneAsync(Guid id, UpdateWarehouseZoneRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteWarehouseZoneAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<WarehouseLocationDto>> GetWarehouseLocationsAsync(Guid? zoneId, CancellationToken cancellationToken);
    Task<WarehouseLocationDto> CreateWarehouseLocationAsync(CreateWarehouseLocationRequest request, CancellationToken cancellationToken);
    Task<WarehouseLocationDto?> UpdateWarehouseLocationAsync(Guid id, UpdateWarehouseLocationRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteWarehouseLocationAsync(Guid id, CancellationToken cancellationToken);
}
