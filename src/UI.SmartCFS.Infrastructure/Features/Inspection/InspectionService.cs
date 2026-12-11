using System.Data;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Inspection.DTOs;
using UI.SmartCFS.Application.Features.Inspection.Interfaces;
using UI.SmartCFS.Domain.Entities.Inspection;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Inspection;

public sealed class InspectionService : IInspectionService
{
    private readonly AppDbContext _db;
    public InspectionService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<CargoInspectionDto>> GetInspectionsAsync(Guid? cargoId, CancellationToken ct)
    {
        var q = _db.CargoInspections.AsNoTracking().AsQueryable();
        if (cargoId.HasValue) q = q.Where(x => x.CargoId == cargoId.Value);
        return await q.OrderByDescending(x => x.CreatedAt).Select(x => new CargoInspectionDto(
            x.Id, x.InspectionCode, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.InboundReceiptId, x.InspectionType, x.ExpectedQuantity, x.ActualQuantity, x.Condition,
            x.HasDamage, x.DamageDescription, x.Status, x.InspectedBy, x.InspectedAt, x.Notes)).ToListAsync(ct);
    }

    public async Task<CargoInspectionDto> CreateInspectionAsync(CreateCargoInspectionRequest r, Guid? userId, CancellationToken ct)
    {
        ValidateCode(r.InspectionCode);
        if (string.IsNullOrWhiteSpace(r.InspectionType) || string.IsNullOrWhiteSpace(r.Condition) ||
            r.ExpectedQuantity < 0 || r.ActualQuantity < 0)
            throw new InvalidOperationException("Thông tin kiểm tra không hợp lệ.");
        var cargo = await _db.Cargoes.FirstOrDefaultAsync(x => x.Id == r.CargoId, ct)
            ?? throw new InvalidOperationException("Hàng hóa không tồn tại.");
        if (r.InboundReceiptId.HasValue && !await _db.InboundReceipts.AnyAsync(
            x => x.Id == r.InboundReceiptId && x.ShipmentId == cargo.ShipmentId, ct))
            throw new InvalidOperationException("Phiếu nhập không thuộc lô hàng của hàng hóa đang kiểm tra.");
        var code = r.InspectionCode.Trim();
        if (await _db.CargoInspections.AnyAsync(x => x.InspectionCode == code, ct))
            throw new InvalidOperationException("Mã kiểm tra đã tồn tại.");
        var e = new CargoInspection { InspectionCode = code, CargoId = r.CargoId,
            InboundReceiptId = r.InboundReceiptId, InspectionType = r.InspectionType.Trim(),
            ExpectedQuantity = r.ExpectedQuantity, ActualQuantity = r.ActualQuantity,
            Condition = r.Condition.Trim(), HasDamage = r.HasDamage, DamageDescription = Clean(r.DamageDescription),
            Status = "Completed", InspectedBy = userId, InspectedAt = DateTime.UtcNow, Notes = Clean(r.Notes) };
        _db.CargoInspections.Add(e); await _db.SaveChangesAsync(ct);
        return await InspectionDtoAsync(e.Id, ct);
    }

    public async Task<IReadOnlyList<CargoDiscrepancyDto>> GetDiscrepanciesAsync(Guid? cargoId, string? status, CancellationToken ct)
    {
        var q = _db.CargoDiscrepancies.AsNoTracking().AsQueryable();
        if (cargoId.HasValue) q = q.Where(x => x.CargoId == cargoId.Value);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        return await q.OrderByDescending(x => x.CreatedAt).Select(x => new CargoDiscrepancyDto(
            x.Id, x.DiscrepancyCode, x.CargoInspectionId, x.CargoId,
            _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.DiscrepancyType, x.ExpectedQuantity, x.ActualQuantity, x.Description, x.Severity,
            x.Status, x.ReportedBy, x.ResolvedBy, x.ResolvedAt, x.ResolutionNotes)).ToListAsync(ct);
    }

    public async Task<CargoDiscrepancyDto> CreateDiscrepancyAsync(CreateCargoDiscrepancyRequest r, Guid? userId, CancellationToken ct)
    {
        ValidateCode(r.DiscrepancyCode);
        if (string.IsNullOrWhiteSpace(r.DiscrepancyType) || string.IsNullOrWhiteSpace(r.Description) ||
            string.IsNullOrWhiteSpace(r.Severity) ||
            (r.ExpectedQuantity.HasValue && r.ExpectedQuantity.Value < 0) ||
            (r.ActualQuantity.HasValue && r.ActualQuantity.Value < 0) ||
            !new[] { "Low", "Medium", "High", "Critical" }.Contains(r.Severity, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Loại, mô tả, mức độ hoặc số lượng sai lệch không hợp lệ.");
        var inspection = await _db.CargoInspections.FirstOrDefaultAsync(x => x.Id == r.CargoInspectionId, ct)
            ?? throw new InvalidOperationException("Phiếu kiểm tra không tồn tại.");
        var code = r.DiscrepancyCode.Trim();
        if (await _db.CargoDiscrepancies.AnyAsync(x => x.DiscrepancyCode == code, ct))
            throw new InvalidOperationException("Mã sai lệch đã tồn tại.");
        var e = new CargoDiscrepancy { DiscrepancyCode = code, CargoInspectionId = inspection.Id,
            CargoId = inspection.CargoId, DiscrepancyType = r.DiscrepancyType.Trim(),
            ExpectedQuantity = r.ExpectedQuantity, ActualQuantity = r.ActualQuantity,
            Description = r.Description.Trim(), Severity = r.Severity.Trim(), ReportedBy = userId };
        _db.CargoDiscrepancies.Add(e); await _db.SaveChangesAsync(ct);
        return await DiscrepancyDtoAsync(e.Id, ct);
    }

    public async Task<CargoDiscrepancyDto?> ResolveDiscrepancyAsync(Guid id, string resolutionNotes, Guid? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(resolutionNotes))
            throw new InvalidOperationException("Cần ghi chú cách xử lý sai lệch.");
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var e = await _db.CargoDiscrepancies.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        if (e.Status == "Resolved") throw new InvalidOperationException("Sai lệch đã được xử lý trước đó.");
        e.Status = "Resolved"; e.ResolvedBy = userId; e.ResolvedAt = DateTime.UtcNow;
        e.ResolutionNotes = resolutionNotes.Trim(); await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await DiscrepancyDtoAsync(id, ct);
    }

    public async Task<IReadOnlyList<CargoHoldDto>> GetHoldsAsync(Guid? cargoId, bool activeOnly, CancellationToken ct)
    {
        var q = _db.CargoHolds.AsNoTracking().AsQueryable();
        if (cargoId.HasValue) q = q.Where(x => x.CargoId == cargoId.Value);
        if (activeOnly) q = q.Where(x => x.Status == "Active");
        return await q.OrderByDescending(x => x.HeldAt).Select(x => new CargoHoldDto(
            x.Id, x.HoldCode, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.CargoDiscrepancyId, x.HoldReason, x.Status, x.HeldBy, x.HeldAt,
            x.ReleasedBy, x.ReleasedAt, x.ReleaseNotes, x.Notes)).ToListAsync(ct);
    }

    public async Task<CargoHoldDto> CreateHoldAsync(CreateCargoHoldRequest r, Guid? userId, CancellationToken ct)
    {
        ValidateCode(r.HoldCode);
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (string.IsNullOrWhiteSpace(r.HoldReason)) throw new InvalidOperationException("Lý do giữ hàng không được để trống.");
        if (!await _db.Cargoes.AnyAsync(x => x.Id == r.CargoId, ct))
            throw new InvalidOperationException("Hàng hóa không tồn tại.");
        if (r.CargoDiscrepancyId.HasValue && !await _db.CargoDiscrepancies.AnyAsync(
            x => x.Id == r.CargoDiscrepancyId && x.CargoId == r.CargoId, ct))
            throw new InvalidOperationException("Sai lệch không thuộc hàng hóa này.");
        if (await _db.CargoHolds.AnyAsync(x => x.HoldCode == r.HoldCode.Trim(), ct))
            throw new InvalidOperationException("Mã giữ hàng đã tồn tại.");
        if (await _db.CargoHolds.AnyAsync(x => x.CargoId == r.CargoId && x.Status == "Active", ct))
            throw new InvalidOperationException("Hàng hóa đã có lệnh giữ đang hoạt động.");
        var e = new CargoHold { HoldCode = r.HoldCode.Trim(), CargoId = r.CargoId,
            CargoDiscrepancyId = r.CargoDiscrepancyId, HoldReason = r.HoldReason.Trim(),
            HeldBy = userId, Notes = Clean(r.Notes) };
        _db.CargoHolds.Add(e); await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await HoldDtoAsync(e.Id, ct);
    }

    public async Task<CargoHoldDto?> ReleaseHoldAsync(Guid id, ReleaseCargoHoldRequest r, Guid? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.ReleaseNotes)) throw new InvalidOperationException("Cần ghi chú lý do giải phóng hàng.");
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var e = await _db.CargoHolds.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        if (e.Status != "Active") throw new InvalidOperationException("Lệnh giữ hàng không còn hiệu lực.");
        e.Status = "Released"; e.ReleasedBy = userId; e.ReleasedAt = DateTime.UtcNow;
        e.ReleaseNotes = r.ReleaseNotes.Trim(); await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await HoldDtoAsync(id, ct);
    }

    private Task<CargoInspectionDto> InspectionDtoAsync(Guid id, CancellationToken ct) =>
        _db.CargoInspections.Where(x => x.Id == id).Select(x => new CargoInspectionDto(x.Id,
            x.InspectionCode, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.InboundReceiptId, x.InspectionType, x.ExpectedQuantity, x.ActualQuantity, x.Condition,
            x.HasDamage, x.DamageDescription, x.Status, x.InspectedBy, x.InspectedAt, x.Notes)).SingleAsync(ct);
    private Task<CargoDiscrepancyDto> DiscrepancyDtoAsync(Guid id, CancellationToken ct) =>
        _db.CargoDiscrepancies.Where(x => x.Id == id).Select(x => new CargoDiscrepancyDto(x.Id,
            x.DiscrepancyCode, x.CargoInspectionId, x.CargoId,
            _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.DiscrepancyType, x.ExpectedQuantity, x.ActualQuantity, x.Description, x.Severity,
            x.Status, x.ReportedBy, x.ResolvedBy, x.ResolvedAt, x.ResolutionNotes)).SingleAsync(ct);
    private Task<CargoHoldDto> HoldDtoAsync(Guid id, CancellationToken ct) =>
        _db.CargoHolds.Where(x => x.Id == id).Select(x => new CargoHoldDto(x.Id, x.HoldCode,
            x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.CargoDiscrepancyId, x.HoldReason, x.Status, x.HeldBy, x.HeldAt,
            x.ReleasedBy, x.ReleasedAt, x.ReleaseNotes, x.Notes)).SingleAsync(ct);

    private static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    private static void ValidateCode(string? x)
    { if (string.IsNullOrWhiteSpace(x) || x.Trim().Length > 50) throw new InvalidOperationException("Mã không được để trống và tối đa 50 ký tự."); }
}
