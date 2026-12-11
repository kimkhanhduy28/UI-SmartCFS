using UI.SmartCFS.Application.Features.Inventory.DTOs;

namespace UI.SmartCFS.Application.Features.Inventory.Interfaces;

public interface IInventoryCountService
{
    Task<IReadOnlyList<InventoryCountDto>> GetCountsAsync(string? status, CancellationToken ct);
    Task<InventoryCountDto> CreateCountAsync(CreateInventoryCountRequest request, Guid? userId, CancellationToken ct);
    Task<InventoryCountDto?> ApproveCountAsync(Guid id, Guid? userId, CancellationToken ct);
    Task<InventoryCountDto?> CancelCountAsync(Guid id, Guid? userId, CancellationToken ct);
}
