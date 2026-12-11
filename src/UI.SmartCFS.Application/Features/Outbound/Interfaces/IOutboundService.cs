using UI.SmartCFS.Application.Features.Outbound.DTOs;

namespace UI.SmartCFS.Application.Features.Outbound.Interfaces;

public interface IOutboundService
{
    Task<IReadOnlyList<OutboundOrderDto>> GetOrdersAsync(string? status, Guid? customerId, CancellationToken ct);
    Task<OutboundOrderDto> CreateOrderAsync(CreateOutboundOrderRequest request, Guid? userId, CancellationToken ct);
    Task<OutboundOrderDto?> UpdateOrderStatusAsync(Guid id, string status, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<PickingTaskDto>> GetPickingTasksAsync(Guid? orderId, string? status, CancellationToken ct);
    Task<PickingTaskDto> CreatePickingTaskAsync(CreatePickingTaskRequest request, CancellationToken ct);
    Task<PickingTaskDto?> CompletePickingTaskAsync(Guid id, CompletePickingTaskRequest request, Guid? userId, CancellationToken ct);
    Task<PickingTaskDto?> CancelPickingTaskAsync(Guid id, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<OutboundInspectionDto>> GetInspectionsAsync(Guid? orderId, CancellationToken ct);
    Task<OutboundInspectionDto> CreateInspectionAsync(CreateOutboundInspectionRequest request, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<ReleaseCheckDto>> GetReleaseChecksAsync(Guid? orderId, CancellationToken ct);
    Task<ReleaseCheckDto> CreateReleaseCheckAsync(CreateReleaseCheckRequest request, Guid? userId, CancellationToken ct);
    Task<CargoHandoverDto> CreateHandoverAsync(CreateCargoHandoverRequest request, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<CargoHandoverDto>> GetHandoversAsync(Guid? orderId, CancellationToken ct);
}
