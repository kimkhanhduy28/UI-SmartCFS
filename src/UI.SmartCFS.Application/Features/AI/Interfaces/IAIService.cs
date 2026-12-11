using UI.SmartCFS.Application.Features.AI.DTOs;

namespace UI.SmartCFS.Application.Features.AI.Interfaces;

public interface IAIService
{
    Task<IReadOnlyList<AIRequestDto>> GetRequestsAsync(string? status, CancellationToken ct);
    Task<AIRequestDto> CreateRequestAsync(CreateAIRequest request, Guid? userId, CancellationToken ct);
    Task<AIResultDto> CompleteRequestAsync(Guid id, CompleteAIRequest request, CancellationToken ct);
    Task<IReadOnlyList<AIAlertDto>> GetAlertsAsync(string? status, string? severity, CancellationToken ct);
    Task<AIAlertDto> CreateAlertAsync(CreateAIAlertRequest request, CancellationToken ct);
    Task<AIAlertDto?> ResolveAlertAsync(Guid id, string resolutionNotes, Guid? userId, CancellationToken ct);
}
