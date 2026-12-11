using UI.SmartCFS.Application.Features.Documents.DTOs;

namespace UI.SmartCFS.Application.Features.Documents.Interfaces;

public interface IDocumentService
{
    Task<IReadOnlyList<CargoDocumentDto>> GetDocumentsAsync(Guid? shipmentId, Guid? cargoId, Guid? outboundOrderId, string? status, CancellationToken ct);
    Task<CargoDocumentDto?> GetDocumentAsync(Guid id, CancellationToken ct);
    Task<CargoDocumentDto> CreateDocumentAsync(CreateCargoDocumentRequest request, Guid? userId, CancellationToken ct);
    Task<CargoDocumentDto?> AttachUploadedFileAsync(Guid id, string fileName, string relativePath, string contentType, long fileSize, Guid? userId, CancellationToken ct);
    Task<CargoDocumentDto?> UpdateDocumentStatusAsync(Guid id, string status, CancellationToken ct);
    Task<DocumentVerificationDto> VerifyDocumentAsync(Guid id, VerifyDocumentRequest request, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<DocumentVerificationDto>> GetVerificationsAsync(Guid documentId, CancellationToken ct);
    Task<DocumentVersionDto> AddVersionAsync(Guid documentId, AddDocumentVersionRequest request, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<DocumentVersionDto>> GetVersionsAsync(Guid documentId, CancellationToken ct);
}
