namespace UI.SmartCFS.Infrastructure.Features.Documents;

public interface IDocumentFileStorage
{
    Task<string> SaveAsync(Guid documentId, string originalFileName, Stream content, CancellationToken cancellationToken);
    Task<Stream?> OpenReadAsync(string relativePath, CancellationToken cancellationToken);
    Task DeleteAsync(string relativePath, CancellationToken cancellationToken);
}
