namespace UI.SmartCFS.Application.Features.AI.DTOs;

public sealed record CreateAIRequest(string RequestCode, string ModelName, string TaskType, string? InputData);
public sealed record AIRequestDto(Guid Id, string RequestCode, string ModelName, string TaskType, string? InputData, string Status, Guid? RequestedBy, DateTime RequestedAt, DateTime? StartedAt, DateTime? CompletedAt, string? ErrorMessage);
public sealed record CompleteAIRequest(string ResultType, string? OutputData, decimal? ConfidenceScore, string? Explanation);
public sealed record AIResultDto(Guid Id, Guid AIRequestId, string ResultType, string? OutputData, decimal? ConfidenceScore, string? Explanation, string Status, DateTime GeneratedAt);
public sealed record CreateAIAlertRequest(string AlertCode, Guid? AIRequestId, string AlertType, string Title, string Description, string Severity, Guid? RelatedCargoId, Guid? RelatedWarehouseId, Guid? AssignedTo);
public sealed record AIAlertDto(Guid Id, string AlertCode, Guid? AIRequestId, string AlertType, string Title, string Description, string Severity, string Status, Guid? RelatedCargoId, Guid? RelatedWarehouseId, Guid? AssignedTo, Guid? ResolvedBy, DateTime? ResolvedAt, string? ResolutionNotes, DateTime CreatedAt);
