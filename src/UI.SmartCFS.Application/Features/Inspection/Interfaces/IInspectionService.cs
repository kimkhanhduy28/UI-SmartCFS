using UI.SmartCFS.Application.Features.Inspection.DTOs;

namespace UI.SmartCFS.Application.Features.Inspection.Interfaces;

public interface IInspectionService
{
    Task<IReadOnlyList<CargoInspectionDto>> GetInspectionsAsync(Guid? cargoId, CancellationToken ct);
    Task<CargoInspectionDto> CreateInspectionAsync(CreateCargoInspectionRequest request, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<CargoDiscrepancyDto>> GetDiscrepanciesAsync(Guid? cargoId, string? status, CancellationToken ct);
    Task<CargoDiscrepancyDto> CreateDiscrepancyAsync(CreateCargoDiscrepancyRequest request, Guid? userId, CancellationToken ct);
    Task<CargoDiscrepancyDto?> ResolveDiscrepancyAsync(Guid id, string resolutionNotes, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<CargoHoldDto>> GetHoldsAsync(Guid? cargoId, bool activeOnly, CancellationToken ct);
    Task<CargoHoldDto> CreateHoldAsync(CreateCargoHoldRequest request, Guid? userId, CancellationToken ct);
    Task<CargoHoldDto?> ReleaseHoldAsync(Guid id, ReleaseCargoHoldRequest request, Guid? userId, CancellationToken ct);
}
