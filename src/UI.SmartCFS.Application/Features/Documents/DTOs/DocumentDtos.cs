namespace UI.SmartCFS.Application.Features.Documents.DTOs;

public sealed record CreateCargoDocumentRequest(string DocumentCode, string DocumentName, string DocumentType,
    Guid? ShipmentId, Guid? CargoId, Guid? OutboundOrderId, string? FileName, string? FilePath,
    string? FileType, long? FileSize, DateTime? ExpiryDate, string? Notes);
public sealed record CargoDocumentDto(Guid Id, string DocumentCode, string DocumentName, string DocumentType,
    Guid? ShipmentId, Guid? CargoId, Guid? OutboundOrderId, string? FileName, string? FilePath,
    string? FileType, long? FileSize, string Status, DateTime? ExpiryDate, Guid? UploadedBy,
    DateTime? UploadedAt, string? Notes);
public sealed record VerifyDocumentRequest(string VerificationCode, bool IsValid, string? VerificationResult, string? RejectionReason);
public sealed record DocumentVerificationDto(Guid Id, Guid CargoDocumentId, string VerificationCode,
    bool IsValid, string Status, string? VerificationResult, string? RejectionReason,
    Guid? VerifiedBy, DateTime? VerifiedAt);
public sealed record AddDocumentVersionRequest(string FileName, string FilePath, long? FileSize,
    string? FileType, string? ChangeDescription);
public sealed record DocumentVersionDto(Guid Id, Guid CargoDocumentId, int VersionNumber,
    string FileName, string FilePath, long? FileSize, string? FileType, string? ChangeDescription,
    Guid? UploadedBy, DateTime UploadedAt);
