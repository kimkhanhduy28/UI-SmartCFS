using UI.SmartCFS.Application.Features.Inbound.DTOs;

namespace UI.SmartCFS.Application.Features.Inbound.Interfaces;

public interface IInboundService
{
    Task<IReadOnlyList<ShipmentDto>> GetShipmentsAsync(CancellationToken ct);
    Task<ShipmentDto> CreateShipmentAsync(CreateShipmentRequest request, CancellationToken ct);
    Task<ShipmentDto?> UpdateShipmentAsync(Guid id, UpdateShipmentRequest request, CancellationToken ct);
    Task<bool> DeleteShipmentAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<ContainerDto>> GetContainersAsync(CancellationToken ct);
    Task<ContainerDto> CreateContainerAsync(CreateContainerRequest request, CancellationToken ct);
    Task<ContainerDto?> UpdateContainerAsync(Guid id, UpdateContainerRequest request, CancellationToken ct);
    Task<bool> DeleteContainerAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<BillOfLadingDto>> GetBillsOfLadingAsync(Guid? shipmentId, CancellationToken ct);
    Task<BillOfLadingDto> CreateBillOfLadingAsync(CreateBillOfLadingRequest request, CancellationToken ct);
    Task<BillOfLadingDto?> UpdateBillOfLadingAsync(Guid id, UpdateBillOfLadingRequest request, CancellationToken ct);
    Task<bool> DeleteBillOfLadingAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<InboundReceiptDto>> GetReceiptsAsync(Guid? shipmentId, CancellationToken ct);
    Task<InboundReceiptReconciliationDto?> GetReceiptReconciliationAsync(Guid id, CancellationToken ct);
    Task<InboundReceiptDto> CreateReceiptAsync(CreateInboundReceiptRequest request, Guid? userId, CancellationToken ct);
    Task<InboundReceiptDto?> UpdateReceiptAsync(Guid id, UpdateInboundReceiptRequest request, CancellationToken ct);
    Task<bool> DeleteReceiptAsync(Guid id, CancellationToken ct);
    Task<InboundReceiptDto?> PutawayReceiptAsync(Guid id, PutawayInboundReceiptRequest request, Guid? userId, CancellationToken ct);

    Task<CargoTraceabilityDto?> GetCargoTraceabilityAsync(string cargoCode, CancellationToken ct);
    Task<IReadOnlyList<CargoDto>> GetCargoAsync(Guid? shipmentId, CancellationToken ct);
    Task<CargoDto> CreateCargoAsync(CreateCargoRequest request, CancellationToken ct);
    Task<CargoDto?> UpdateCargoAsync(Guid id, UpdateCargoRequest request, CancellationToken ct);
    Task<bool> DeleteCargoAsync(Guid id, CancellationToken ct);
}
