using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Documents.DTOs;
using UI.SmartCFS.Application.Features.Documents.Interfaces;
using UI.SmartCFS.Domain.Entities.Documents;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Documents;

public sealed class DocumentService : IDocumentService
{
    private readonly AppDbContext _db;
    public DocumentService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<CargoDocumentDto>> GetDocumentsAsync(Guid? shipmentId, Guid? cargoId, Guid? outboundOrderId, string? status, CancellationToken ct)
    {
        var q = _db.CargoDocuments.AsNoTracking().AsQueryable();
        if (shipmentId.HasValue) q = q.Where(x => x.ShipmentId == shipmentId);
        if (cargoId.HasValue) q = q.Where(x => x.CargoId == cargoId);
        if (outboundOrderId.HasValue) q = q.Where(x => x.OutboundOrderId == outboundOrderId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        return await q.OrderByDescending(x => x.CreatedAt).Select(x => ToDto(x)).ToListAsync(ct);
    }

    public async Task<CargoDocumentDto?> GetDocumentAsync(Guid id, CancellationToken ct)
    {
        var document = await _db.CargoDocuments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return document is null ? null : ToDto(document);
    }

    public async Task<CargoDocumentDto> CreateDocumentAsync(CreateCargoDocumentRequest r, Guid? userId, CancellationToken ct)
    {
        Code(r.DocumentCode);
        if (string.IsNullOrWhiteSpace(r.DocumentName) || string.IsNullOrWhiteSpace(r.DocumentType))
            throw new InvalidOperationException("Tên và loại chứng từ là bắt buộc.");
        if (r.ShipmentId is null && r.CargoId is null && r.OutboundOrderId is null)
            throw new InvalidOperationException("Chứng từ phải liên kết với lô hàng, hàng hóa hoặc đơn xuất.");
        if (r.ShipmentId.HasValue && !await _db.Shipments.AnyAsync(x => x.Id == r.ShipmentId, ct)) throw new InvalidOperationException("Lô hàng không tồn tại.");
        if (r.CargoId.HasValue && !await _db.Cargoes.AnyAsync(x => x.Id == r.CargoId, ct)) throw new InvalidOperationException("Hàng hóa không tồn tại.");
        if (r.OutboundOrderId.HasValue && !await _db.OutboundOrders.AnyAsync(x => x.Id == r.OutboundOrderId, ct)) throw new InvalidOperationException("Đơn xuất không tồn tại.");
        if (r.CargoId.HasValue && r.ShipmentId.HasValue && !await _db.Cargoes.AnyAsync(
            x => x.Id == r.CargoId && x.ShipmentId == r.ShipmentId, ct))
            throw new InvalidOperationException("Hàng hóa không thuộc lô hàng được liên kết.");
        if (r.CargoId.HasValue && r.OutboundOrderId.HasValue && !await _db.OutboundOrderDetails.AnyAsync(
            x => x.OutboundOrderId == r.OutboundOrderId && x.CargoId == r.CargoId, ct))
            throw new InvalidOperationException("Hàng hóa không thuộc đơn xuất được liên kết.");
        if (r.ShipmentId.HasValue && r.OutboundOrderId.HasValue)
        {
            var shipmentCustomerId = await _db.Shipments.Where(x => x.Id == r.ShipmentId).Select(x => x.CustomerId).SingleAsync(ct);
            var orderCustomerId = await _db.OutboundOrders.Where(x => x.Id == r.OutboundOrderId).Select(x => x.CustomerId).SingleAsync(ct);
            if (shipmentCustomerId != orderCustomerId)
                throw new InvalidOperationException("Lô hàng và đơn xuất không cùng khách hàng.");
        }
        if (await _db.CargoDocuments.AnyAsync(x => x.DocumentCode == r.DocumentCode.Trim(), ct)) throw new InvalidOperationException("Mã chứng từ đã tồn tại.");
        if (r.FileSize < 0) throw new InvalidOperationException("Kích thước tệp không hợp lệ.");
        var e = new CargoDocument { DocumentCode = r.DocumentCode.Trim(), DocumentName = r.DocumentName.Trim(),
            DocumentType = r.DocumentType.Trim(), ShipmentId = r.ShipmentId, CargoId = r.CargoId,
            OutboundOrderId = r.OutboundOrderId, FileName = Clean(r.FileName), FilePath = Clean(r.FilePath),
            FileType = Clean(r.FileType), FileSize = r.FileSize, ExpiryDate = r.ExpiryDate,
            UploadedBy = userId, UploadedAt = DateTime.UtcNow, Notes = Clean(r.Notes),
            Status = "Pending" };
        _db.CargoDocuments.Add(e); await _db.SaveChangesAsync(ct);
        return ToDto(e);
    }

    public async Task<CargoDocumentDto?> AttachUploadedFileAsync(Guid id, string fileName, string relativePath, string contentType, long fileSize, Guid? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(relativePath) || fileSize <= 0)
            throw new InvalidOperationException("Thông tin tệp tải lên không hợp lệ.");
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var document = await _db.CargoDocuments.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (document is null) return null;

        var nextVersion = (await _db.DocumentVersions
            .Where(x => x.CargoDocumentId == id)
            .Select(x => (int?)x.VersionNumber)
            .MaxAsync(ct) ?? 0) + 1;

        _db.DocumentVersions.Add(new DocumentVersion
        {
            CargoDocumentId = id,
            VersionNumber = nextVersion,
            FileName = fileName,
            FilePath = relativePath,
            FileSize = fileSize,
            FileType = contentType,
            ChangeDescription = "Tải tệp lên hệ thống",
            UploadedBy = userId
        });

        document.FileName = fileName;
        document.FilePath = relativePath;
        document.FileType = contentType;
        document.FileSize = fileSize;
        document.UploadedBy = userId;
        document.UploadedAt = DateTime.UtcNow;
        document.Status = "Pending";

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(document);
    }

    public async Task<CargoDocumentDto?> UpdateDocumentStatusAsync(Guid id, string status, CancellationToken ct)
    {
        if (status is not ("Pending" or "Verified" or "Rejected" or "Expired" or "Archived"))
            throw new InvalidOperationException("Trạng thái chứng từ không hợp lệ.");
        var e = await _db.CargoDocuments.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        if (status == "Verified")
            throw new InvalidOperationException("Không thể đặt trạng thái hợp lệ trực tiếp; hãy sử dụng quy trình xác minh chứng từ.");
        e.Status = status; await _db.SaveChangesAsync(ct);
        return ToDto(e);
    }

    public async Task<DocumentVerificationDto> VerifyDocumentAsync(Guid id, VerifyDocumentRequest r, Guid? userId, CancellationToken ct)
    {
        Code(r.VerificationCode);
        var doc = await _db.CargoDocuments.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("Chứng từ không tồn tại.");
        if (doc.Status != "Pending")
            throw new InvalidOperationException("Chỉ được xác minh chứng từ đang ở trạng thái chờ xác minh.");
        if (await _db.DocumentVerifications.AnyAsync(x => x.VerificationCode == r.VerificationCode.Trim(), ct))
            throw new InvalidOperationException("Mã xác minh đã tồn tại.");
        if (!r.IsValid && string.IsNullOrWhiteSpace(r.RejectionReason))
            throw new InvalidOperationException("Cần nêu lý do từ chối chứng từ.");
        var e = new DocumentVerification { CargoDocumentId = id, VerificationCode = r.VerificationCode.Trim(),
            IsValid = r.IsValid, Status = r.IsValid ? "Verified" : "Rejected",
            VerificationResult = Clean(r.VerificationResult), RejectionReason = Clean(r.RejectionReason),
            VerifiedBy = userId, VerifiedAt = DateTime.UtcNow };
        _db.DocumentVerifications.Add(e);
        doc.Status = r.IsValid ? "Verified" : "Rejected";
        await _db.SaveChangesAsync(ct);
        return ToDto(e);
    }

    public async Task<IReadOnlyList<DocumentVerificationDto>> GetVerificationsAsync(Guid documentId, CancellationToken ct)
    {
        if (!await _db.CargoDocuments.AnyAsync(x => x.Id == documentId, ct)) throw new InvalidOperationException("Chứng từ không tồn tại.");
        return await _db.DocumentVerifications.AsNoTracking().Where(x => x.CargoDocumentId == documentId)
            .OrderByDescending(x => x.CreatedAt).Select(x => ToDto(x)).ToListAsync(ct);
    }

    public async Task<DocumentVersionDto> AddVersionAsync(Guid documentId, AddDocumentVersionRequest r, Guid? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.FileName) || string.IsNullOrWhiteSpace(r.FilePath))
            throw new InvalidOperationException("Tên tệp và đường dẫn tệp là bắt buộc.");
        if (r.FileSize < 0) throw new InvalidOperationException("Kích thước tệp không hợp lệ.");
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var document = await _db.CargoDocuments.FirstOrDefaultAsync(x => x.Id == documentId, ct)
            ?? throw new InvalidOperationException("Chứng từ không tồn tại.");
        var number = (await _db.DocumentVersions.Where(x => x.CargoDocumentId == documentId).Select(x => (int?)x.VersionNumber).MaxAsync(ct) ?? 0) + 1;
        var e = new DocumentVersion { CargoDocumentId = documentId, VersionNumber = number,
            FileName = r.FileName.Trim(), FilePath = r.FilePath.Trim(), FileSize = r.FileSize,
            FileType = Clean(r.FileType), ChangeDescription = Clean(r.ChangeDescription), UploadedBy = userId };
        _db.DocumentVersions.Add(e);
        document.Status = "Pending";
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(e);
    }

    public async Task<IReadOnlyList<DocumentVersionDto>> GetVersionsAsync(Guid documentId, CancellationToken ct)
    {
        if (!await _db.CargoDocuments.AnyAsync(x => x.Id == documentId, ct)) throw new InvalidOperationException("Chứng từ không tồn tại.");
        return await _db.DocumentVersions.AsNoTracking().Where(x => x.CargoDocumentId == documentId)
            .OrderByDescending(x => x.VersionNumber).Select(x => ToDto(x)).ToListAsync(ct);
    }

    private static CargoDocumentDto ToDto(CargoDocument x) => new(x.Id, x.DocumentCode, x.DocumentName,
        x.DocumentType, x.ShipmentId, x.CargoId, x.OutboundOrderId, x.FileName, x.FilePath,
        x.FileType, x.FileSize, x.Status, x.ExpiryDate, x.UploadedBy, x.UploadedAt, x.Notes);
    private static DocumentVerificationDto ToDto(DocumentVerification x) => new(x.Id, x.CargoDocumentId,
        x.VerificationCode, x.IsValid, x.Status, x.VerificationResult, x.RejectionReason, x.VerifiedBy, x.VerifiedAt);
    private static DocumentVersionDto ToDto(DocumentVersion x) => new(x.Id, x.CargoDocumentId, x.VersionNumber,
        x.FileName, x.FilePath, x.FileSize, x.FileType, x.ChangeDescription, x.UploadedBy, x.UploadedAt);
    private static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    private static void Code(string? x) { if (string.IsNullOrWhiteSpace(x) || x.Trim().Length > 50) throw new InvalidOperationException("Mã bắt buộc và tối đa 50 ký tự."); }
}
