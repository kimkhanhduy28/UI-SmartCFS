using UI.SmartCFS.Application.Features.Inventory.DTOs;

namespace UI.SmartCFS.Application.Features.Inventory.Interfaces;

public interface IInventoryService
{
    Task<IReadOnlyList<InventoryBalanceDto>> GetBalancesAsync(Guid? locationId, Guid? cargoId, CancellationToken ct);
    Task<IReadOnlyList<InventoryMovementDto>> GetMovementsAsync(Guid? cargoId, DateTime? from, DateTime? to, CancellationToken ct, string? movementType = null, Guid? locationId = null, string? referenceCode = null);
    Task<InventoryMovementDto> CreateMovementAsync(CreateInventoryMovementRequest request, Guid? userId, CancellationToken ct);
    Task<InventorySummaryDto> GetSummaryAsync(Guid? warehouseId, CancellationToken ct);
}
