using UI.SmartCFS.Application.Features.Inventory.DTOs;

namespace UI.SmartCFS.Application.Features.Inventory.Interfaces;

public interface IInventoryService
{
    Task<IReadOnlyList<InventoryBalanceDto>> GetBalancesAsync(Guid? locationId, Guid? cargoId, CancellationToken ct);
    Task<IReadOnlyList<InventoryMovementDto>> GetMovementsAsync(Guid? cargoId, DateTime? from, DateTime? to, CancellationToken ct);
    Task<InventoryMovementDto> CreateMovementAsync(CreateInventoryMovementRequest request, Guid? userId, CancellationToken ct);\n    Task<InventorySummaryDto> GetSummaryAsync(Guid? warehouseId, CancellationToken ct);
}
