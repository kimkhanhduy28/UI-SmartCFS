using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Inbound.DTOs;
using UI.SmartCFS.Application.Features.Inbound.Interfaces;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Inbound;

public sealed class InboundService : IInboundService
{
    private readonly AppDbContext _db;
    public InboundService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<ShipmentDto>> GetShipmentsAsync(CancellationToken ct) =>
        await _db.Shipments.AsNoTracking().OrderByDescending(x => x.CreatedAt)
            .Select(x => new ShipmentDto(x.Id, x.ShipmentCode, x.CustomerId,
                _db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.CustomerCode).FirstOrDefault() ?? "",
                _db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.CompanyName).FirstOrDefault() ?? "",
                x.Description, x.CargoType, x.Status, x.ExpectedArrival, x.ActualArrival)).ToListAsync(ct);

    public async Task<ShipmentDto> CreateShipmentAsync(CreateShipmentRequest r, CancellationToken ct)
    {
        ValidateCode(r.ShipmentCode);
        if (string.IsNullOrWhiteSpace(r.CargoType)) throw new InvalidOperationException("Loại hàng không được để trống.");
        if (!await _db.Customers.AnyAsync(x => x.Id == r.CustomerId && x.IsActive, ct))
            throw new InvalidOperationException("Khách hàng không tồn tại hoặc đã ngừng hoạt động.");
        var code = r.ShipmentCode.Trim();
        if (await _db.Shipments.AnyAsync(x => x.ShipmentCode == code, ct))
            throw new InvalidOperationException("Mã lô hàng đã tồn tại.");
        var e = new Shipment { ShipmentCode = code, CustomerId = r.CustomerId, Description = Clean(r.Description),
            CargoType = r.CargoType.Trim(), ExpectedArrival = r.ExpectedArrival };
        _db.Shipments.Add(e); await _db.SaveChangesAsync(ct); return await ShipmentDtoAsync(e.Id, ct);
    }

    public async Task<ShipmentDto?> UpdateShipmentAsync(Guid id, UpdateShipmentRequest r, CancellationToken ct)
    {
        ValidateCode(r.ShipmentCode);
        if (string.IsNullOrWhiteSpace(r.CargoType) || string.IsNullOrWhiteSpace(r.Status))
            throw new InvalidOperationException("Loại hàng và trạng thái không được để trống.");
        var e = await _db.Shipments.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        if (!await _db.Customers.AnyAsync(x => x.Id == r.CustomerId, ct))
            throw new InvalidOperationException("Khách hàng không tồn tại.");
        if (e.CustomerId != r.CustomerId)
        {
            if (!await _db.Customers.AnyAsync(x => x.Id == r.CustomerId && x.IsActive, ct))
                throw new InvalidOperationException("Khách hàng mới đã ngừng hoạt động.");
            if (await _db.Cargoes.AnyAsync(x => x.ShipmentId == id, ct) ||
                await _db.InboundReceipts.AnyAsync(x => x.ShipmentId == id, ct) ||
                await _db.BillOfLadings.AnyAsync(x => x.ShipmentId == id, ct) ||
                await _db.ServiceCharges.AnyAsync(x => x.ShipmentId == id, ct) ||
                await _db.CargoDocuments.AnyAsync(x => x.ShipmentId == id, ct))
                throw new InvalidOperationException("Không thể đổi chủ lô hàng sau khi đã phát sinh nghiệp vụ hoặc hàng hóa; hãy tạo lô hàng mới.");
        }
        var code = r.ShipmentCode.Trim();
        if (await _db.Shipments.AnyAsync(x => x.Id != id && x.ShipmentCode == code, ct))
            throw new InvalidOperationException("Mã lô hàng đã tồn tại.");
        e.ShipmentCode = code; e.CustomerId = r.CustomerId; e.Description = Clean(r.Description);
        e.CargoType = r.CargoType.Trim(); e.Status = r.Status.Trim();
        e.ExpectedArrival = r.ExpectedArrival; e.ActualArrival = r.ActualArrival;
        await _db.SaveChangesAsync(ct); return await ShipmentDtoAsync(id, ct);
    }

    public async Task<bool> DeleteShipmentAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.Shipments.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        if (await _db.BillOfLadings.AnyAsync(x => x.ShipmentId == id, ct) ||
            await _db.InboundReceipts.AnyAsync(x => x.ShipmentId == id, ct) ||
            await _db.Cargoes.AnyAsync(x => x.ShipmentId == id, ct) ||
            await _db.ServiceCharges.AnyAsync(x => x.ShipmentId == id, ct) ||
            await _db.CargoDocuments.AnyAsync(x => x.ShipmentId == id, ct))
            throw new InvalidOperationException("Lô hàng đã có dữ liệu nghiệp vụ, không thể xóa.");
        _db.Shipments.Remove(e); await _db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<ContainerDto>> GetContainersAsync(CancellationToken ct) =>
        await _db.Containers.AsNoTracking().OrderBy(x => x.ContainerNumber)
            .Select(x => new ContainerDto(x.Id, x.ContainerNumber, x.ContainerType, x.MaxWeight,
                x.SealNumber, x.Status, x.ArrivalDate)).ToListAsync(ct);

    public async Task<ContainerDto> CreateContainerAsync(CreateContainerRequest r, CancellationToken ct)
    {
        ValidateCode(r.ContainerNumber);
        if (string.IsNullOrWhiteSpace(r.ContainerType)) throw new InvalidOperationException("Loại container không được để trống.");
        if (r.MaxWeight < 0) throw new InvalidOperationException("Trọng lượng tối đa không được âm.");
        var number = r.ContainerNumber.Trim().ToUpperInvariant();
        if (await _db.Containers.AnyAsync(x => x.ContainerNumber == number, ct))
            throw new InvalidOperationException("Số container đã tồn tại.");
        var e = new Container { ContainerNumber = number, ContainerType = r.ContainerType.Trim(),
            MaxWeight = r.MaxWeight, SealNumber = Clean(r.SealNumber), ArrivalDate = r.ArrivalDate };
        _db.Containers.Add(e); await _db.SaveChangesAsync(ct); return ToDto(e);
    }

    public async Task<ContainerDto?> UpdateContainerAsync(Guid id, UpdateContainerRequest r, CancellationToken ct)
    {
        ValidateCode(r.ContainerNumber);
        if (string.IsNullOrWhiteSpace(r.ContainerType) || string.IsNullOrWhiteSpace(r.Status) || r.MaxWeight < 0)
            throw new InvalidOperationException("Thông tin container không hợp lệ.");
        var e = await _db.Containers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        var number = r.ContainerNumber.Trim().ToUpperInvariant();
        if (await _db.Containers.AnyAsync(x => x.Id != id && x.ContainerNumber == number, ct))
            throw new InvalidOperationException("Số container đã tồn tại.");
        var hasReceiptHistory = await _db.InboundReceipts.AnyAsync(x => x.ContainerId == id, ct);
        if (hasReceiptHistory &&
            (!string.Equals(e.ContainerNumber, number, StringComparison.OrdinalIgnoreCase) ||
             !string.Equals(e.ContainerType, r.ContainerType.Trim(), StringComparison.Ordinal) ||
             e.MaxWeight != r.MaxWeight))
            throw new InvalidOperationException("Không thể thay đổi số hiệu, loại hoặc tải trọng container sau khi đã phát sinh phiếu nhập; hãy tạo container mới.");
        e.ContainerNumber = number; e.ContainerType = r.ContainerType.Trim(); e.MaxWeight = r.MaxWeight;
        e.SealNumber = Clean(r.SealNumber); e.Status = r.Status.Trim(); e.ArrivalDate = r.ArrivalDate;
        await _db.SaveChangesAsync(ct); return ToDto(e);
    }

    public async Task<bool> DeleteContainerAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.Containers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        if (await _db.InboundReceipts.AnyAsync(x => x.ContainerId == id, ct))
            throw new InvalidOperationException("Container đã có phiếu nhập, không thể xóa.");
        _db.Containers.Remove(e); await _db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<BillOfLadingDto>> GetBillsOfLadingAsync(Guid? shipmentId, CancellationToken ct)
    {
        var q = _db.BillOfLadings.AsNoTracking().AsQueryable();
        if (shipmentId.HasValue) q = q.Where(x => x.ShipmentId == shipmentId.Value);
        return await q.OrderByDescending(x => x.CreatedAt).Select(x => new BillOfLadingDto(
            x.Id, x.BLNumber, x.ShipmentId,
            _db.Shipments.Where(s => s.Id == x.ShipmentId).Select(s => s.ShipmentCode).FirstOrDefault() ?? "",
            x.Shipper, x.Consignee, x.NotifyParty, x.PortOfLoading, x.PortOfDischarge, x.IssueDate)).ToListAsync(ct);
    }

    public async Task<BillOfLadingDto> CreateBillOfLadingAsync(CreateBillOfLadingRequest r, CancellationToken ct)
    {
        ValidateCode(r.BLNumber);
        if (!await _db.Shipments.AnyAsync(x => x.Id == r.ShipmentId, ct))
            throw new InvalidOperationException("Lô hàng không tồn tại.");
        var number = r.BLNumber.Trim();
        if (await _db.BillOfLadings.AnyAsync(x => x.BLNumber == number, ct))
            throw new InvalidOperationException("Số vận đơn đã tồn tại.");
        var e = new BillOfLading { BLNumber = number, ShipmentId = r.ShipmentId, Shipper = Clean(r.Shipper),
            Consignee = Clean(r.Consignee), NotifyParty = Clean(r.NotifyParty), PortOfLoading = Clean(r.PortOfLoading),
            PortOfDischarge = Clean(r.PortOfDischarge), IssueDate = r.IssueDate };
        _db.BillOfLadings.Add(e); await _db.SaveChangesAsync(ct); return await BillDtoAsync(e.Id, ct);
    }

    public async Task<BillOfLadingDto?> UpdateBillOfLadingAsync(Guid id, UpdateBillOfLadingRequest r, CancellationToken ct)
    {
        ValidateCode(r.BLNumber);
        var e = await _db.BillOfLadings.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        if (!await _db.Shipments.AnyAsync(x => x.Id == r.ShipmentId, ct))
            throw new InvalidOperationException("Lô hàng không tồn tại.");
        var number = r.BLNumber.Trim();
        if (await _db.BillOfLadings.AnyAsync(x => x.Id != id && x.BLNumber == number, ct))
            throw new InvalidOperationException("Số vận đơn đã tồn tại.");
        if (await _db.InboundReceipts.AnyAsync(x => x.ShipmentId == e.ShipmentId, ct) &&
            (e.ShipmentId != r.ShipmentId || e.BLNumber != number))
            throw new InvalidOperationException("Không thể đổi số vận đơn hoặc lô hàng sau khi đã phát sinh phiếu nhập.");
        e.BLNumber = number; e.ShipmentId = r.ShipmentId; e.Shipper = Clean(r.Shipper);
        e.Consignee = Clean(r.Consignee); e.NotifyParty = Clean(r.NotifyParty);
        e.PortOfLoading = Clean(r.PortOfLoading); e.PortOfDischarge = Clean(r.PortOfDischarge); e.IssueDate = r.IssueDate;
        await _db.SaveChangesAsync(ct); return await BillDtoAsync(id, ct);
    }

    public async Task<bool> DeleteBillOfLadingAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.BillOfLadings.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        if (await _db.InboundReceipts.AnyAsync(x => x.ShipmentId == e.ShipmentId, ct) ||
            await _db.Cargoes.AnyAsync(x => x.ShipmentId == e.ShipmentId, ct) ||
            await _db.ServiceCharges.AnyAsync(x => x.ShipmentId == e.ShipmentId, ct) ||
            await _db.CargoDocuments.AnyAsync(x => x.ShipmentId == e.ShipmentId, ct))
            throw new InvalidOperationException("Không thể xóa vận đơn sau khi lô hàng đã phát sinh nghiệp vụ nhập kho hoặc nghiệp vụ liên quan.");
        _db.BillOfLadings.Remove(e); await _db.SaveChangesAsync(ct); return true;    }

    public async Task<IReadOnlyList<InboundReceiptDto>> GetReceiptsAsync(Guid? shipmentId, CancellationToken ct)
    {
        var q = _db.InboundReceipts.AsNoTracking().AsQueryable();
        if (shipmentId.HasValue) q = q.Where(x => x.ShipmentId == shipmentId.Value);
        return await q.OrderByDescending(x => x.ReceivedAt).Select(x => new InboundReceiptDto(
            x.Id, x.ReceiptCode, x.ShipmentId,
            _db.Shipments.Where(s => s.Id == x.ShipmentId).Select(s => s.ShipmentCode).FirstOrDefault() ?? "",
            x.ContainerId, _db.Containers.Where(c => c.Id == x.ContainerId).Select(c => c.ContainerNumber).FirstOrDefault() ?? "",
            x.ReceivedAt, x.ReceivedBy, x.Status, x.Notes)).ToListAsync(ct);
    }

    public async Task<InboundReceiptReconciliationDto?> GetReceiptReconciliationAsync(Guid id, CancellationToken ct)
    {
        var receipt = await _db.InboundReceipts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (receipt is null) return null;

        var inspections = await _db.CargoInspections.AsNoTracking()
            .Where(x => x.InboundReceiptId == id).ToListAsync(ct);
        // A shipment may be split across multiple inbound receipts. Reconcile only
        // cargo explicitly inspected against this receipt, not every cargo on shipment.
        var receiptCargoIds = inspections.Select(x => x.CargoId).Distinct().ToArray();
        var cargoItems = receiptCargoIds.Length == 0
            ? new List<Cargo>()
            : await _db.Cargoes.AsNoTracking()
                .Where(x => receiptCargoIds.Contains(x.Id) && x.ShipmentId == receipt.ShipmentId)
                .OrderBy(x => x.CargoCode).ToListAsync(ct);
        var inspectionIds = inspections.Select(x => x.Id).Distinct().ToArray();
        var discrepancies = inspectionIds.Length == 0
            ? new List<(Guid InspectionId, string Status, string Code, DateTime CreatedAt)>()
            : (await _db.CargoDiscrepancies.AsNoTracking()
                .Where(x => inspectionIds.Contains(x.CargoInspectionId))
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new { x.CargoInspectionId, x.Status, x.DiscrepancyCode, x.CreatedAt })
                .ToListAsync(ct))
                .Select(x => (InspectionId: x.CargoInspectionId, Status: x.Status, Code: x.DiscrepancyCode, CreatedAt: x.CreatedAt)).ToList();

        var movements = await _db.InventoryMovements.AsNoTracking()
            .Where(x => x.ReferenceCode == receipt.ReceiptCode && x.MovementType == "IN")
            .GroupBy(x => x.CargoId)
            .Select(g => new { CargoId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToDictionaryAsync(x => x.CargoId, x => x.Quantity, ct);

        var lines = new List<InboundReceiptReconciliationLineDto>(cargoItems.Count);
        foreach (var cargo in cargoItems)
        {
            var cargoInspections = inspections.Where(x => x.CargoId == cargo.Id).ToList();
            var latest = cargoInspections
                .OrderByDescending(x => x.InspectedAt ?? x.CreatedAt)
                .ThenByDescending(x => x.CreatedAt).FirstOrDefault();
            var putaway = movements.GetValueOrDefault(cargo.Id);
            var cargoInspectionIds = cargoInspections.Select(x => x.Id).ToHashSet();
            var discrepancy = discrepancies
                .Where(x => cargoInspectionIds.Contains(x.InspectionId))
                .OrderBy(x => string.Equals(x.Status, "Resolved", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ThenByDescending(x => x.CreatedAt)
                .FirstOrDefault();

            var variance = latest is null || latest.Status != "Completed"
                ? (decimal?)null
                : latest.ActualQuantity - cargo.Quantity;
            var status = latest is null ? "NotInspected" :
                latest.Status != "Completed" ? "PendingInspection" :
                variance < 0 ? "Shortage" : variance > 0 ? "Excess" : "Matched";
            var remaining = latest is null || latest.Status != "Completed"
                ? 0m
                : Math.Max(0m, latest.ActualQuantity - putaway);

            lines.Add(new InboundReceiptReconciliationLineDto(cargo.Id, cargo.CargoCode, cargo.CargoName,
                cargo.Quantity, latest?.ExpectedQuantity, latest?.ActualQuantity, putaway, remaining,
                variance, status, discrepancy.Status, discrepancy.Code));
        }

        return new InboundReceiptReconciliationDto(receipt.Id, receipt.ReceiptCode, receipt.Status,
            DateTime.UtcNow, lines);
    }

    public async Task<InboundReceiptDto> CreateReceiptAsync(CreateInboundReceiptRequest r, Guid? userId, CancellationToken ct)
    {
        ValidateCode(r.ReceiptCode);
        if (!await _db.Shipments.AnyAsync(x => x.Id == r.ShipmentId, ct) ||
            !await _db.Containers.AnyAsync(x => x.Id == r.ContainerId, ct))
            throw new InvalidOperationException("Lô hàng hoặc container không tồn tại.");
        var code = r.ReceiptCode.Trim();
        if (await _db.InboundReceipts.AnyAsync(x => x.ReceiptCode == code, ct))
            throw new InvalidOperationException("Mã phiếu nhập đã tồn tại.");
        var e = new InboundReceipt { ReceiptCode = code, ShipmentId = r.ShipmentId, ContainerId = r.ContainerId,
            ReceivedAt = r.ReceivedAt, ReceivedBy = userId, Notes = Clean(r.Notes) };
        _db.InboundReceipts.Add(e); await _db.SaveChangesAsync(ct); return await ReceiptDtoAsync(e.Id, ct);
    }

    public async Task<InboundReceiptDto?> UpdateReceiptAsync(Guid id, UpdateInboundReceiptRequest r, CancellationToken ct)
    {
        ValidateCode(r.ReceiptCode);
        if (string.IsNullOrWhiteSpace(r.Status)) throw new InvalidOperationException("Trạng thái không được để trống.");
        var e = await _db.InboundReceipts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        var hasPostedInbound = await _db.InventoryMovements.AnyAsync(
            x => x.ReferenceCode == e.ReceiptCode && x.MovementType == "IN", ct);
        if (e.Status == "Stored")
            throw new InvalidOperationException("Phiếu nhập đã hoàn tất đưa hàng vào kho, không thể chỉnh sửa.");
        if (hasPostedInbound && !string.Equals(e.ReceiptCode, r.ReceiptCode.Trim(), StringComparison.Ordinal))
            throw new InvalidOperationException("Không thể đổi mã phiếu sau khi đã phát sinh nhập kho vì mã này liên kết sổ biến động tồn.");
        if ((e.ShipmentId != r.ShipmentId || e.ContainerId != r.ContainerId) &&
            await _db.CargoInspections.AnyAsync(x => x.InboundReceiptId == id, ct))
            throw new InvalidOperationException("Không thể đổi lô hàng hoặc container sau khi đã kiểm đếm thực tế; hãy tạo phiếu nhập mới để bảo toàn lịch sử kiểm tra.");
        if (!string.Equals(r.Status, e.Status, StringComparison.Ordinal))
            throw new InvalidOperationException("Không được tự thay đổi trạng thái phiếu nhập. Chỉ nghiệp vụ đưa hàng vào kho mới được chuyển trạng thái sang Stored.");
        if (!await _db.Shipments.AnyAsync(x => x.Id == r.ShipmentId, ct) ||
            !await _db.Containers.AnyAsync(x => x.Id == r.ContainerId, ct))
            throw new InvalidOperationException("Lô hàng hoặc container không tồn tại.");
        var code = r.ReceiptCode.Trim();
        if (await _db.InboundReceipts.AnyAsync(x => x.Id != id && x.ReceiptCode == code, ct))
            throw new InvalidOperationException("Mã phiếu nhập đã tồn tại.");
        e.ReceiptCode = code; e.ShipmentId = r.ShipmentId; e.ContainerId = r.ContainerId;
        e.ReceivedAt = r.ReceivedAt; e.Notes = Clean(r.Notes);
        await _db.SaveChangesAsync(ct); return await ReceiptDtoAsync(id, ct);
    }

    public async Task<InboundReceiptDto?> PutawayReceiptAsync(Guid id, PutawayInboundReceiptRequest request, Guid? userId, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var receipt = await _db.InboundReceipts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (receipt is null) return null;
        if (receipt.Status == "Stored")
            throw new InvalidOperationException("Phiếu nhập này đã hoàn tất đưa toàn bộ số lượng đã kiểm đếm vào kho.");
        if (request.Lines is null || request.Lines.Count == 0)
            throw new InvalidOperationException("Phiếu đưa hàng vào kho phải có ít nhất một dòng.");
        if (request.Lines.Any(x => x.Quantity <= 0))
            throw new InvalidOperationException("Số lượng đưa vào kho phải lớn hơn 0.");
        if (request.Lines.GroupBy(x => new { x.CargoId, x.LocationId }).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Không được trùng hàng hóa và vị trí trong cùng phiếu.");
        
        // Physical inspection is mandatory before inventory can be increased.
        // OCR/declaration quantities are not treated as physically received quantities.
        foreach (var cargoGroup in request.Lines.GroupBy(x => x.CargoId))
        {
            var requestedQuantity = cargoGroup.Sum(x => x.Quantity);
            // Keep the complete inspection history: a newer pending inspection must
            // invalidate an older completed count, and re-inspections replace rather
            // than accumulate physical quantities.
            var inspections = await _db.CargoInspections
                .Where(x => x.CargoId == cargoGroup.Key && x.InboundReceiptId == receipt.Id)
                .ToListAsync(ct);
            var latestInspection = inspections
                .OrderByDescending(x => x.InspectedAt ?? x.CreatedAt)
                .ThenByDescending(x => x.CreatedAt)
                .FirstOrDefault();
            if (latestInspection is null || latestInspection.Status != "Completed")
                throw new InvalidOperationException("Hàng hóa chưa có kết quả kiểm đếm thực tế mới nhất đã hoàn tất cho phiếu nhập này.");

            var inspectedQuantity = latestInspection.ActualQuantity;
            var alreadyPutAwayForReceipt = await _db.InventoryMovements
                .Where(x => x.ReferenceCode == receipt.ReceiptCode &&
                            x.CargoId == cargoGroup.Key && x.MovementType == "IN")
                .SumAsync(x => (decimal?)x.Quantity, ct) ?? 0m;
            if (alreadyPutAwayForReceipt + requestedQuantity > inspectedQuantity)
                throw new InvalidOperationException("Tổng số lượng đã và đang đưa vào kho vượt số lượng kiểm đếm thực tế của phiếu nhập.");

            var inspectionIds = inspections.Select(x => x.Id).ToArray();
            if (await _db.CargoDiscrepancies.AnyAsync(
                    x => inspectionIds.Contains(x.CargoInspectionId) && x.Status != "Resolved", ct))
                throw new InvalidOperationException("Hàng hóa còn sai lệch chưa được xử lý; không thể đưa vào kho.");

            if (await _db.CargoHolds.AnyAsync(
                    x => x.CargoId == cargoGroup.Key && x.Status == "Active", ct))
                throw new InvalidOperationException("Hàng hóa đang bị giữ; không thể đưa vào kho.");
        }

        foreach (var line in request.Lines)
        {
            var cargo = await _db.Cargoes.FirstOrDefaultAsync(x => x.Id == line.CargoId && x.ShipmentId == receipt.ShipmentId, ct)
                ?? throw new InvalidOperationException("Hàng hóa không thuộc lô hàng của phiếu nhập.");
            var location = await _db.WarehouseLocations.Include(x => x.Zone)
                .FirstOrDefaultAsync(x => x.Id == line.LocationId && x.IsActive, ct)
                ?? throw new InvalidOperationException("Vị trí lưu trữ không tồn tại hoặc đã ngừng hoạt động.");
            if (await _db.CargoHolds.AnyAsync(x => x.CargoId == line.CargoId && x.Status == "Active", ct))
                throw new InvalidOperationException($"Hàng hóa {cargo.CargoCode} đang bị giữ, không thể nhập vào vị trí lưu trữ.");
            var locationHasPendingCount = await (                from detail in _db.InventoryCountDetails
                join count in _db.InventoryCounts on detail.InventoryCountId equals count.Id
                where detail.LocationId == line.LocationId && count.Status == "Pending"
                select detail.Id).AnyAsync(ct);
            if (locationHasPendingCount)
                throw new InvalidOperationException("Vị trí đích đang được kiểm kê, không thể nhập hàng vào lúc này.");

            var locationCargoIds = request.Lines.Where(x => x.LocationId == line.LocationId)
                .Select(x => x.CargoId).Distinct().ToArray();
            var locationCargo = await _db.Cargoes.Where(x => locationCargoIds.Contains(x.Id)).ToListAsync(ct);
            var locationCargoMap = locationCargo.ToDictionary(x => x.Id);
            var incomingWeight = request.Lines.Where(x => x.LocationId == line.LocationId)
                .Sum(x => locationCargoMap[x.CargoId].Quantity > 0
                    ? (locationCargoMap[x.CargoId].GrossWeight ?? 0m) / locationCargoMap[x.CargoId].Quantity * x.Quantity : 0m);
            var incomingVolume = request.Lines.Where(x => x.LocationId == line.LocationId)
                .Sum(x => locationCargoMap[x.CargoId].Quantity > 0
                    ? (locationCargoMap[x.CargoId].Volume ?? 0m) / locationCargoMap[x.CargoId].Quantity * x.Quantity : 0m);
            var occupied = await (from stockBalance in _db.InventoryBalances.AsNoTracking()
                                  join item in _db.Cargoes.AsNoTracking() on stockBalance.CargoId equals item.Id
                                  where stockBalance.LocationId == line.LocationId
                                  select new
                                  {
                                      Weight = item.Quantity > 0 ? (item.GrossWeight ?? 0m) / item.Quantity * stockBalance.QuantityOnHand : 0m,
                                      Volume = item.Quantity > 0 ? (item.Volume ?? 0m) / item.Quantity * stockBalance.QuantityOnHand : 0m
                                  }).ToListAsync(ct);
            if (location.MaxWeight.HasValue && occupied.Sum(x => x.Weight) + incomingWeight > location.MaxWeight.Value)
                throw new InvalidOperationException($"Đưa hàng vào vị trí {location.LocationCode} sẽ vượt tải trọng tối đa.");
            if (location.MaxVolume.HasValue && occupied.Sum(x => x.Volume) + incomingVolume > location.MaxVolume.Value)
                throw new InvalidOperationException($"Đưa hàng vào vị trí {location.LocationCode} sẽ vượt thể tích tối đa.");

            var cargoPutawayTotal = request.Lines.Where(x => x.CargoId == line.CargoId).Sum(x => x.Quantity);
            var alreadyStored = await _db.InventoryMovements
                .Where(x => x.CargoId == line.CargoId && x.MovementType == "IN")
                .SumAsync(x => (decimal?)x.Quantity, ct) ?? 0m;
            if (alreadyStored + cargoPutawayTotal > cargo.Quantity)
                throw new InvalidOperationException($"Số lượng nhập kho của {cargo.CargoCode} vượt số lượng khai báo trên lô hàng.");
            var balance = await _db.InventoryBalances.FirstOrDefaultAsync(
                x => x.CargoId == line.CargoId && x.LocationId == line.LocationId, ct);
            if (balance is null)
            {
                balance = new InventoryBalance { CargoId = line.CargoId, LocationId = line.LocationId,
                    QuantityOnHand = line.Quantity, Status = "Available", LastUpdatedAt = DateTime.UtcNow };
                _db.InventoryBalances.Add(balance);
            }
            else
            {
                if (balance.QuantityOnHand < 0 || balance.QuantityReserved < 0 ||
                    balance.QuantityReserved > balance.QuantityOnHand)
                    throw new InvalidOperationException("Dữ liệu tồn kho không hợp lệ: số lượng giữ chỗ phải nằm trong khoảng từ 0 đến tồn thực tế.");
                balance.QuantityOnHand += line.Quantity;
                balance.Status = "Available";
                balance.LastUpdatedAt = DateTime.UtcNow;
            }
            _db.InventoryMovements.Add(new InventoryMovement
            {
                CargoId = line.CargoId, ToLocationId = line.LocationId, MovementType = "IN",
                Quantity = line.Quantity, ReferenceCode = receipt.ReceiptCode,
                Notes = string.IsNullOrWhiteSpace(line.Notes) ? "Đưa hàng vào vị trí lưu trữ từ phiếu nhập" : line.Notes.Trim(),
                PerformedBy = userId, MovementDate = DateTime.UtcNow
            });
        }
        // A receipt may be put away in multiple batches. Keep it open until every
        // latest completed physical inspection quantity linked to this receipt has
        // been fully posted to inventory. Declared paperwork quantity is not used
        // to infer the physical quantity actually received.
        var receiptInspections = await _db.CargoInspections
            .Where(x => x.InboundReceiptId == receipt.Id)
            .ToListAsync(ct);
        var latestReceiptInspections = receiptInspections
            .GroupBy(x => x.CargoId)
            .Select(g => g.OrderByDescending(x => x.InspectedAt ?? x.CreatedAt)
                .ThenByDescending(x => x.CreatedAt).First())
            .ToList();
        var allInspectedCargoPutAway = latestReceiptInspections.Count > 0 &&
            latestReceiptInspections.All(x => x.Status == "Completed");
        if (allInspectedCargoPutAway)
        {
            foreach (var inspection in latestReceiptInspections)
            {
                var putAwayQuantity = await _db.InventoryMovements
                    .Where(x => x.ReferenceCode == receipt.ReceiptCode &&
                                x.CargoId == inspection.CargoId && x.MovementType == "IN")
                    .SumAsync(x => (decimal?)x.Quantity, ct) ?? 0m;
                // Current request lines are tracked but not persisted until SaveChanges.
                putAwayQuantity += request.Lines
                    .Where(x => x.CargoId == inspection.CargoId)
                    .Sum(x => x.Quantity);
                if (putAwayQuantity < inspection.ActualQuantity)
                {
                    allInspectedCargoPutAway = false;
                    break;
                }
            }
        }
        receipt.Status = allInspectedCargoPutAway ? "Stored" : "Partial";
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ReceiptDtoAsync(id, ct);
    }

    public async Task<bool> DeleteReceiptAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.InboundReceipts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        if (e.Status == "Stored" || await _db.InventoryMovements.AnyAsync(
                x => x.ReferenceCode == e.ReceiptCode && x.MovementType == "IN", ct))
            throw new InvalidOperationException("Phiếu nhập đã phát sinh tồn kho, không thể xóa.");
        if (await _db.CargoInspections.AnyAsync(x => x.InboundReceiptId == id, ct))
            throw new InvalidOperationException("Phiếu nhập đã có dữ liệu kiểm tra, không thể xóa.");
        _db.InboundReceipts.Remove(e); await _db.SaveChangesAsync(ct); return true;
    }


    public async Task<CargoTraceabilityDto?> GetCargoTraceabilityAsync(string cargoCode, CancellationToken ct)
    {
        var code = cargoCode?.Trim();
        if (string.IsNullOrWhiteSpace(code)) throw new InvalidOperationException("Mã hàng hóa không được để trống.");
        var cargoId = await _db.Cargoes.AsNoTracking()
            .Where(x => x.CargoCode == code).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (!cargoId.HasValue) return null;

        var cargo = await CargoDtoAsync(cargoId.Value, ct);
        var shipment = await ShipmentDtoAsync(cargo.ShipmentId, ct);
        var bills = await _db.BillOfLadings.AsNoTracking().Where(x => x.ShipmentId == cargo.ShipmentId)
            .OrderBy(x => x.IssueDate).Select(x => new BillOfLadingDto(x.Id, x.BLNumber, x.ShipmentId,
                shipment.ShipmentCode, x.Shipper, x.Consignee, x.NotifyParty, x.PortOfLoading,
                x.PortOfDischarge, x.IssueDate)).ToListAsync(ct);

        var inspections = await _db.CargoInspections.AsNoTracking().Where(x => x.CargoId == cargoId.Value)
            .OrderBy(x => x.CreatedAt).Select(x => new CargoTraceInspectionDto(x.Id, x.InspectionCode,
                x.InboundReceiptId, x.InspectionType, x.ExpectedQuantity, x.ActualQuantity, x.Condition,
                x.HasDamage, x.DamageDescription, x.Status, x.InspectedAt, x.Notes)).ToListAsync(ct);
        var inspectionIds = inspections.Select(x => x.Id).ToArray();
        var discrepancies = await _db.CargoDiscrepancies.AsNoTracking().Where(x => x.CargoId == cargoId.Value)
            .OrderBy(x => x.CreatedAt).Select(x => new CargoTraceDiscrepancyDto(x.Id, x.DiscrepancyCode,
                x.CargoInspectionId, x.DiscrepancyType, x.ExpectedQuantity, x.ActualQuantity,
                x.Description, x.Severity, x.Status, x.CreatedAt, x.ResolvedAt, x.ResolutionNotes))
            .ToListAsync(ct);
        var holds = await _db.CargoHolds.AsNoTracking().Where(x => x.CargoId == cargoId.Value)
            .OrderBy(x => x.HeldAt).Select(x => new CargoTraceHoldDto(x.Id, x.HoldCode, x.HoldReason,
                x.Status, x.HeldAt, x.ReleasedAt, x.ReleaseNotes)).ToListAsync(ct);
        var balances = await _db.InventoryBalances.AsNoTracking().Where(x => x.CargoId == cargoId.Value)
            .OrderBy(x => x.LocationId).Select(x => new CargoTraceBalanceDto(x.LocationId,
                _db.WarehouseLocations.Where(l => l.Id == x.LocationId).Select(l => l.LocationCode).FirstOrDefault() ?? "",
                x.QuantityOnHand, x.QuantityReserved, x.QuantityOnHand - x.QuantityReserved,
                x.Status, x.LastUpdatedAt)).ToListAsync(ct);
        var movements = await _db.InventoryMovements.AsNoTracking().Where(x => x.CargoId == cargoId.Value)
            .OrderBy(x => x.MovementDate).Select(x => new CargoTraceMovementDto(x.Id, x.MovementType,
                x.Quantity, x.FromLocationId,
                x.FromLocationId == null ? null : _db.WarehouseLocations.Where(l => l.Id == x.FromLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                x.ToLocationId,
                x.ToLocationId == null ? null : _db.WarehouseLocations.Where(l => l.Id == x.ToLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                x.ReferenceCode, x.Notes, x.MovementDate)).ToListAsync(ct);

        var receiptIds = inspections.Where(x => x.InboundReceiptId.HasValue)
            .Select(x => x.InboundReceiptId!.Value).Distinct().ToArray();
        var receipts = await _db.InboundReceipts.AsNoTracking().Where(x => receiptIds.Contains(x.Id))
            .OrderBy(x => x.ReceivedAt).Select(x => new InboundReceiptDto(x.Id, x.ReceiptCode,
                x.ShipmentId, shipment.ShipmentCode, x.ContainerId,
                _db.Containers.Where(c => c.Id == x.ContainerId).Select(c => c.ContainerNumber).FirstOrDefault() ?? "",
                x.ReceivedAt, x.ReceivedBy, x.Status, x.Notes)).ToListAsync(ct);

        return new CargoTraceabilityDto(cargo, shipment, bills, receipts, inspections,
            discrepancies, holds, balances, movements);
    }

    public async Task<IReadOnlyList<CargoDto>> GetCargoAsync(Guid? shipmentId, CancellationToken ct)
    {
        var q = _db.Cargoes.AsNoTracking().AsQueryable();
        if (shipmentId.HasValue) q = q.Where(x => x.ShipmentId == shipmentId.Value);
        return await q.OrderBy(x => x.CargoCode).Select(x => new CargoDto(
            x.Id, x.CargoCode, x.ShipmentId,
            _db.Shipments.Where(s => s.Id == x.ShipmentId).Select(s => s.ShipmentCode).FirstOrDefault() ?? "",
            x.CargoName, x.HSCode, x.Description, x.Quantity, x.Unit, x.GrossWeight, x.Volume)).ToListAsync(ct);
    }

    public async Task<CargoDto> CreateCargoAsync(CreateCargoRequest r, CancellationToken ct)
    {
        ValidateCode(r.CargoCode);
        ValidateCargo(r.CargoName, r.Quantity, r.Unit, r.GrossWeight, r.Volume);        if (!await _db.Shipments.AnyAsync(x => x.Id == r.ShipmentId && _db.Customers.Any(c => c.Id == x.CustomerId && c.IsActive), ct))
            throw new InvalidOperationException("Lô hàng không tồn tại hoặc khách hàng đã ngừng hoạt động.");
        var code = r.CargoCode.Trim();
        if (await _db.Cargoes.AnyAsync(x => x.CargoCode == code, ct))
            throw new InvalidOperationException("Mã hàng hóa đã tồn tại.");
        var e = new Cargo { CargoCode = code, ShipmentId = r.ShipmentId, CargoName = r.CargoName.Trim(),
            HSCode = Clean(r.HSCode), Description = Clean(r.Description), Quantity = r.Quantity,
            Unit = r.Unit.Trim(), GrossWeight = r.GrossWeight, Volume = r.Volume };
        _db.Cargoes.Add(e); await _db.SaveChangesAsync(ct); return await CargoDtoAsync(e.Id, ct);
    }

    public async Task<CargoDto?> UpdateCargoAsync(Guid id, UpdateCargoRequest r, CancellationToken ct)
    {
        ValidateCode(r.CargoCode);
        ValidateCargo(r.CargoName, r.Quantity, r.Unit, r.GrossWeight, r.Volume);
        var e = await _db.Cargoes.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        if (!await _db.Shipments.AnyAsync(x => x.Id == r.ShipmentId && _db.Customers.Any(c => c.Id == x.CustomerId && c.IsActive), ct))
            throw new InvalidOperationException("Lô hàng không tồn tại hoặc khách hàng đã ngừng hoạt động.");
        if (e.ShipmentId != r.ShipmentId &&
            (await _db.InboundReceipts.AnyAsync(x => x.ShipmentId == e.ShipmentId, ct) ||
             await _db.BillOfLadings.AnyAsync(x => x.ShipmentId == e.ShipmentId, ct) ||
             await _db.ServiceCharges.AnyAsync(x => x.ShipmentId == e.ShipmentId, ct) ||
             await _db.CargoInspections.AnyAsync(x => x.CargoId == id, ct) ||
             await _db.CargoDocuments.AnyAsync(x => x.CargoId == id, ct) ||
             await _db.CargoHolds.AnyAsync(x => x.CargoId == id, ct) ||
             await _db.OutboundOrderDetails.AnyAsync(x => x.CargoId == id, ct) ||
             await _db.PickingTasks.AnyAsync(x => x.CargoId == id, ct) ||
             await _db.InventoryCountDetails.AnyAsync(x => x.CargoId == id, ct)))
            throw new InvalidOperationException("Không thể chuyển hàng hóa sang lô khác sau khi lô hoặc hàng hóa đã phát sinh nghiệp vụ.");
        var code = r.CargoCode.Trim();
        if (await _db.Cargoes.AnyAsync(x => x.Id != id && x.CargoCode == code, ct))
            throw new InvalidOperationException("Mã hàng hóa đã tồn tại.");
        var hasOperationalHistory =
            await _db.InventoryMovements.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.InventoryBalances.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.CargoInspections.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.CargoDiscrepancies.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.CargoHolds.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.OutboundOrderDetails.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.PickingTasks.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.InventoryCountDetails.AnyAsync(x => x.CargoId == id, ct);
        if (hasOperationalHistory &&
            (e.CargoCode != code || e.ShipmentId != r.ShipmentId || e.Quantity != r.Quantity ||
             e.Unit != r.Unit.Trim() || e.GrossWeight != r.GrossWeight || e.Volume != r.Volume))
            throw new InvalidOperationException(
                "Hàng hóa đã phát sinh nghiệp vụ vận hành. Không thể thay đổi mã hàng, lô hàng, số lượng, đơn vị, khối lượng hoặc thể tích; chỉ được cập nhật thông tin mô tả.");
        e.CargoCode = code; e.ShipmentId = r.ShipmentId; e.CargoName = r.CargoName.Trim();
        e.HSCode = Clean(r.HSCode); e.Description = Clean(r.Description); e.Quantity = r.Quantity;
        e.Unit = r.Unit.Trim(); e.GrossWeight = r.GrossWeight; e.Volume = r.Volume;
        await _db.SaveChangesAsync(ct); return await CargoDtoAsync(id, ct);
    }

    public async Task<bool> DeleteCargoAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.Cargoes.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        if (await _db.InventoryBalances.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.InventoryMovements.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.CargoInspections.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.CargoDiscrepancies.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.CargoHolds.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.CargoDocuments.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.OutboundOrderDetails.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.PickingTasks.AnyAsync(x => x.CargoId == id, ct) ||
            await _db.InventoryCountDetails.AnyAsync(x => x.CargoId == id, ct))
            throw new InvalidOperationException("Hàng hóa đã phát sinh nghiệp vụ, không thể xóa.");
        _db.Cargoes.Remove(e); await _db.SaveChangesAsync(ct); return true;
    }

    private Task<ShipmentDto> ShipmentDtoAsync(Guid id, CancellationToken ct) =>
        _db.Shipments.Where(x => x.Id == id).Select(x => new ShipmentDto(x.Id, x.ShipmentCode, x.CustomerId,
            _db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.CustomerCode).FirstOrDefault() ?? "",
            _db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.CompanyName).FirstOrDefault() ?? "",
            x.Description, x.CargoType, x.Status, x.ExpectedArrival, x.ActualArrival)).SingleAsync(ct);
    private Task<BillOfLadingDto> BillDtoAsync(Guid id, CancellationToken ct) =>
        _db.BillOfLadings.Where(x => x.Id == id).Select(x => new BillOfLadingDto(x.Id, x.BLNumber, x.ShipmentId,
            _db.Shipments.Where(s => s.Id == x.ShipmentId).Select(s => s.ShipmentCode).FirstOrDefault() ?? "",
            x.Shipper, x.Consignee, x.NotifyParty, x.PortOfLoading, x.PortOfDischarge, x.IssueDate)).SingleAsync(ct);
    private Task<InboundReceiptDto> ReceiptDtoAsync(Guid id, CancellationToken ct) =>
        _db.InboundReceipts.Where(x => x.Id == id).Select(x => new InboundReceiptDto(x.Id, x.ReceiptCode,
            x.ShipmentId, _db.Shipments.Where(s => s.Id == x.ShipmentId).Select(s => s.ShipmentCode).FirstOrDefault() ?? "",
            x.ContainerId, _db.Containers.Where(c => c.Id == x.ContainerId).Select(c => c.ContainerNumber).FirstOrDefault() ?? "",
            x.ReceivedAt, x.ReceivedBy, x.Status, x.Notes)).SingleAsync(ct);
    private Task<CargoDto> CargoDtoAsync(Guid id, CancellationToken ct) =>
        _db.Cargoes.Where(x => x.Id == id).Select(x => new CargoDto(x.Id, x.CargoCode, x.ShipmentId,
            _db.Shipments.Where(s => s.Id == x.ShipmentId).Select(s => s.ShipmentCode).FirstOrDefault() ?? "",
            x.CargoName, x.HSCode, x.Description, x.Quantity, x.Unit, x.GrossWeight, x.Volume)).SingleAsync(ct);

    private static ContainerDto ToDto(Container x) =>
        new(x.Id, x.ContainerNumber, x.ContainerType, x.MaxWeight, x.SealNumber, x.Status, x.ArrivalDate);
    private static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    private static void ValidateCode(string? x)
    { if (string.IsNullOrWhiteSpace(x) || x.Trim().Length > 50) throw new InvalidOperationException("Mã không được để trống và tối đa 50 ký tự."); }
    private static void ValidateCargo(string? name, decimal qty, string? unit, decimal? weight, decimal? volume)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200 || string.IsNullOrWhiteSpace(unit))
            throw new InvalidOperationException("Tên hàng và đơn vị tính không được để trống.");
        if (qty <= 0 || weight < 0 || volume < 0) throw new InvalidOperationException("Số lượng phải lớn hơn 0; trọng lượng và thể tích không được âm.");
    }
}