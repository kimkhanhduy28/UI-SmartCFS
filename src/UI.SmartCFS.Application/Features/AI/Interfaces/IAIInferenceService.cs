namespace UI.SmartCFS.Application.Features.AI.Interfaces;

public interface IAIInferenceService
{
    Task ExecuteAsync(Guid requestId, CancellationToken cancellationToken);
}
