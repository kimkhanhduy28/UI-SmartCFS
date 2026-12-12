using System.Data;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Outbound.DTOs;
using UI.SmartCFS.Application.Features.Outbound.Interfaces;
using UI.SmartCFS.Domain.Entities.Outbound;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Outbound;

public sealed class OutboundService : IOutboundService
{
    private readonly AppDbContext _db;
    public OutboundService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<OutboundOrderDto>> GetOrdersAsync(string? status, Guid? customerId, CancellationToken ct)
    {
        var q = _db.OutboundOrders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        if (customerId.HasValue) q = q.Where(x => x.CustomerId == customerId.Value);
        var headers = await q.OrderByDescending(x => x.CreatedAt).Select(x => new
        {
            x.Id, x.OrderCode, x.CustomerId,
            CustomerName = _db.Customers.Where(c => c.Id == x.CustomerId)
                .Select(c => c.CompanyName).FirstOrDefault() ?? "",
            x.ReferenceNumber, x.RequestedDate, x.PlannedReleaseDate,
            x.ActualReleaseDate, x.Status, x.Notes, x.CreatedAt
        }).ToListAsync(ct);
        if (headers.Count == 0) return Array.Empty<OutboundOrderDto>();

        var orderIds = headers.Select(x => x.Id).ToArray();
        var lines = await _db.OutboundOrderDetails.AsNoTracking()
            .Where(x => orderIds.Contains(x.OutboundOrderId))
            .Select(x => new
            {
                x.OutboundOrderId,
                Line = new OutboundOrderLineDto(x.Id, x.CargoId,
                    _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
                    _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoName).FirstOrDefault() ?? "",
                    x.RequestedQuantity, x.ApprovedQuantity, x.ReleasedQuantity, x.Unit, x.Notes)
            }).ToListAsync(ct);
        var linesByOrder = lines.GroupBy(x => x.OutboundOrderId)
            .ToDictionary(x => x.Key, x => (IReadOnlyList<OutboundOrderLineDto>)x.Select(y => y.Line).ToList());

        return headers.Select(order => new OutboundOrderDto(
            order.Id, order.OrderCode, order.CustomerId, order.CustomerName, order.ReferenceNumber,
            order.RequestedDate, order.PlannedReleaseDate, order.ActualReleaseDate, order.Status,
            order.Notes, linesByOrder.TryGetValue(order.Id, out var orderLines)
                ? orderLines : Array.Empty<OutboundOrderLineDto>(), order.CreatedAt)).ToList();
    }

    public async Task<OutboundOrderDto> CreateOrderAsync(CreateOutboundOrderRequest r, Guid? userId, CancellationToken ct)
    {
        Code(r.OrderCode);
        if (r.Lines is null || r.Lines.Count == 0) throw new InvalidOperationException("Đơn xuất phải có ít nhất một dòng hàng.");
        if (!await _db.Customers.AnyAsync(x => x.Id == r.CustomerId && x.IsActive, ct))
            throw new InvalidOperationException("Khách hàng không tồn tại hoặc đã ngừng hoạt động.");
        var code = r.OrderCode.Trim();
        if (await _db.OutboundOrders.AnyAsync(x => x.OrderCode == code, ct))
            throw new InvalidOperationException("Mã đơn xuất đã tồn tại.");
        if (r.Lines.Any(x => x.RequestedQuantity <= 0 || string.IsNullOrWhiteSpace(x.Unit)))
            throw new InvalidOperationException("Số lượng phải lớn hơn 0 và đơn vị không được để trống.");
        if (r.Lines.GroupBy(x => x.CargoId).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Không nhập trùng một mặt hàng trong cùng đơn.");
        foreach (var line in r.Lines)
        {
            var cargoInfo = await (
                from cargo in _db.Cargoes
                join shipment in _db.Shipments on cargo.ShipmentId equals shipment.Id
                where cargo.Id == line.CargoId
                select new { shipment.CustomerId, cargo.Quantity, cargo.Unit }).SingleOrDefaultAsync(ct);
            if (cargoInfo is null)
                throw new InvalidOperationException($"Không tìm thấy hàng hóa hoặc lô hàng của {line.CargoId}.");
            if (cargoInfo.CustomerId != r.CustomerId)
                throw new InvalidOperationException($"Hàng hóa {line.CargoId} không thuộc khách hàng của đơn xuất.");
            if (line.RequestedQuantity > cargoInfo.Quantity)
                throw new InvalidOperationException($"Số lượng yêu cầu của hàng hóa {line.CargoId} vượt số lượng khai báo.");
            if (!string.Equals(line.Unit.Trim(), cargoInfo.Unit.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Đơn vị tính của hàng hóa {line.CargoId} phải khớp với đơn vị khai báo ({cargoInfo.Unit}).");
        }
        var order = new OutboundOrder { OrderCode = code, CustomerId = r.CustomerId,
            ReferenceNumber = Clean(r.ReferenceNumber), RequestedDate = r.RequestedDate,
            PlannedReleaseDate = r.PlannedReleaseDate, Notes = Clean(r.Notes), CreatedBy = userId, Status = "Pending" };
        _db.OutboundOrders.Add(order);
        foreach (var line in r.Lines)
            _db.OutboundOrderDetails.Add(new OutboundOrderDetail { OutboundOrderId = order.Id,
                CargoId = line.CargoId, RequestedQuantity = line.RequestedQuantity,
                ApprovedQuantity = line.RequestedQuantity, Unit = line.Unit.Trim(), Notes = Clean(line.Notes) });
        await _db.SaveChangesAsync(ct);
        return await OrderDtoAsync(order.Id, ct);
    }

    public async Task<OutboundOrderDto?> UpdateOrderStatusAsync(Guid id, string status, Guid? userId, CancellationToken ct)
    {
        var allowed = new[] { "Pending", "Approved", "Picking", "Inspected", "ReadyForRelease", "Released", "Cancelled" };
        if (!allowed.Contains(status)) throw new InvalidOperationException("Trạng thái đơn xuất không hợp lệ.");
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var e = await _db.OutboundOrders.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        var transitions = new Dictionary<string, string[]> {
            ["Pending"] = ["Approved", "Cancelled"], ["Approved"] = ["Picking", "Cancelled"],
            ["Picking"] = ["Inspected", "Cancelled"], ["Inspected"] = ["ReadyForRelease"],
            ["ReadyForRelease"] = ["Released"], ["Released"] = [], ["Cancelled"] = []
        };
        if (!transitions.TryGetValue(e.Status, out var nextStatuses) || !nextStatuses.Contains(status))
            throw new InvalidOperationException($"Trạng thái hiện tại của đơn xuất không hợp lệ hoặc không cho phép chuyển sang {status}.");
        if (status == "Cancelled" && await _db.PickingTasks.AnyAsync(x => x.OutboundOrderId == id && (x.Status != "Cancelled" || x.PickedQuantity > 0), ct))
            throw new InvalidOperationException("Chỉ được hủy đơn khi mọi nhiệm vụ lấy hàng đã hủy và chưa có hàng nào được lấy.");
        if (status == "Picking" && !await _db.PickingTasks.AnyAsync(x => x.OutboundOrderId == id, ct))
            throw new InvalidOperationException("Cần tạo nhiệm vụ lấy hàng trước khi chuyển sang Picking.");
        if (status == "Inspected")
        {
            var cargoIds = await _db.OutboundOrderDetails.Where(x => x.OutboundOrderId == id)
                .Select(x => x.CargoId).ToListAsync(ct);
            var inspectionHistory = await _db.OutboundInspections
                .Where(x => x.OutboundOrderId == id)
                .ToListAsync(ct);
            var latestInspections = inspectionHistory
                .GroupBy(x => x.CargoId)
                .Select(group => group
                    .OrderByDescending(x => x.InspectedAt ?? x.CreatedAt)
                    .ThenByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id)
                    .First())
                .ToDictionary(x => x.CargoId);
            if (cargoIds.Count == 0 || cargoIds.Any(cargoId =>
                    !latestInspections.TryGetValue(cargoId, out var latest) ||
                    latest.Status != "Completed" || !latest.IsPassed))
                throw new InvalidOperationException("Kết quả kiểm tra xuất hàng mới nhất của tất cả hàng hóa phải hoàn tất và đạt.");
        }
        if (status == "ReadyForRelease")
        {
            var lineCargoIds = await _db.OutboundOrderDetails.Where(x => x.OutboundOrderId == id).Select(x => x.CargoId).ToListAsync(ct);
            var checkHistory = await _db.CargoReleaseChecks
                .Where(x => x.OutboundOrderId == id)
                .ToListAsync(ct);
            var latestChecks = checkHistory
                .GroupBy(x => x.CargoId)
                .Select(group => group
                    .OrderByDescending(x => x.CheckedAt ?? x.CreatedAt)
                    .ThenByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id)
                    .First())
                .ToDictionary(x => x.CargoId);
            if (lineCargoIds.Any(cid =>
                    !latestChecks.TryGetValue(cid, out var latest) ||
                    latest.Status != "Passed" ||
                    !latest.CustomsCleared || !latest.DocumentsVerified ||
                    !latest.PaymentCompleted || !latest.CargoNotOnHold))
                throw new InvalidOperationException("Lần kiểm tra điều kiện giải phóng mới nhất chưa đạt: cần đủ thông quan, chứng từ, thanh toán và xác nhận không bị giữ.");
            if (await _db.PickingTasks.AnyAsync(x => x.OutboundOrderId == id && (x.Status != "Completed" && x.Status != "Cancelled"), ct))
                throw new InvalidOperationException("Vẫn còn nhiệm vụ lấy hàng chưa hoàn tất.");
            foreach (var line in await _db.OutboundOrderDetails.Where(x => x.OutboundOrderId == id).ToListAsync(ct))
            {
                var picked = await _db.PickingTasks.Where(x => x.OutboundOrderId == id && x.CargoId == line.CargoId && x.Status == "Completed").SumAsync(x => x.PickedQuantity, ct);
                if (picked < line.ApprovedQuantity)
                    throw new InvalidOperationException($"Số lượng đã lấy chưa đủ cho hàng hóa {line.CargoId}.");
                if (await _db.CargoHolds.AnyAsync(x => x.CargoId == line.CargoId && x.Status == "Active", ct))
                    throw new InvalidOperationException($"Hàng hóa {line.CargoId} đang bị giữ.");
            }
        }
        if (status == "Released")
        {
            var currentStatus = await _db.OutboundOrders.Where(x => x.Id == id).Select(x => x.Status).SingleAsync(ct);
            if (currentStatus != "ReadyForRelease")
                throw new InvalidOperationException("Đơn xuất đã được xử lý hoặc không còn ở trạng thái chờ giải phóng.");
            var details = await _db.OutboundOrderDetails.Where(x => x.OutboundOrderId == id).ToListAsync(ct);
            foreach (var detail in details)
            {
                if (await _db.CargoHolds.AnyAsync(x => x.CargoId == detail.CargoId && x.Status == "Active", ct))
                    throw new InvalidOperationException($"Hàng hóa {detail.CargoId} đang bị giữ, không thể xuất.");
                var tasks = await _db.PickingTasks.Where(x => x.OutboundOrderId == id &&
                    x.CargoId == detail.CargoId && x.Status == "Completed" && x.PickedQuantity > 0).ToListAsync(ct);
                var pickedTotal = tasks.Sum(x => x.PickedQuantity);
                if (pickedTotal < detail.ApprovedQuantity)
                    throw new InvalidOperationException($"Số lượng lấy thực tế chưa đủ cho hàng hóa {detail.CargoId}.");
                foreach (var task in tasks)
                {
                    if (await (from countDetail in _db.InventoryCountDetails
                               join countHeader in _db.InventoryCounts on countDetail.InventoryCountId equals countHeader.Id
                               where countDetail.CargoId == detail.CargoId && countDetail.LocationId == task.LocationId
                                   && countHeader.Status == "Pending"
                               select countDetail.Id).AnyAsync(ct))
                        throw new InvalidOperationException("Hàng hóa tại vị trí lấy đang được kiểm kê; chưa thể giải phóng đơn xuất.");
                    var balance = await _db.InventoryBalances.FirstOrDefaultAsync(
                        x => x.CargoId == detail.CargoId && x.LocationId == task.LocationId, ct);
                    if (balance is null)
                        throw new InvalidOperationException($"Không tìm thấy tồn kho cho nhiệm vụ {task.TaskCode}.");
                    EnsureBalanceInvariant(balance);
                    if (balance.QuantityOnHand < task.PickedQuantity)
                        throw new InvalidOperationException($"Tồn kho tại vị trí lấy hàng không đủ cho nhiệm vụ {task.TaskCode}.");
                    if (balance.QuantityReserved < task.PickedQuantity)
                        throw new InvalidOperationException($"Lượng tồn giữ chỗ không đủ cho nhiệm vụ {task.TaskCode}.");
                    balance.QuantityOnHand -= task.PickedQuantity;
                    balance.QuantityReserved -= task.PickedQuantity;
                    balance.LastUpdatedAt = DateTime.UtcNow;
                    if (balance.QuantityOnHand == 0) balance.Status = "Empty";
                    _db.InventoryMovements.Add(new InventoryMovement { CargoId = detail.CargoId,
                        FromLocationId = task.LocationId, MovementType = "OUT",
                        Quantity = task.PickedQuantity, ReferenceCode = e.OrderCode, PerformedBy = userId,
                        Notes = $"Xuất theo nhiệm vụ lấy hàng {task.TaskCode}", MovementDate = DateTime.UtcNow });
                }
                detail.ReleasedQuantity = pickedTotal;
            }
            e.Status = status; e.ActualReleaseDate = DateTime.UtcNow; e.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return await OrderDtoAsync(id, ct);
        }
        e.Status = status; e.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await OrderDtoAsync(id, ct);
    }

    public async Task<IReadOnlyList<PickingTaskDto>> GetPickingTasksAsync(Guid? orderId, string? status, CancellationToken ct)
    {
        var q = _db.PickingTasks.AsNoTracking().AsQueryable();
        if (orderId.HasValue) q = q.Where(x => x.OutboundOrderId == orderId.Value);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        return await q.OrderByDescending(x => x.CreatedAt).Select(x => new PickingTaskDto(x.Id, x.TaskCode,
            x.OutboundOrderId, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.LocationId, _db.WarehouseLocations.Where(l => l.Id == x.LocationId).Select(l => l.LocationCode).FirstOrDefault() ?? "",
            x.RequestedQuantity, x.PickedQuantity, x.Status, x.AssignedTo, x.CompletedBy, x.StartedAt, x.CompletedAt, x.Notes)).ToListAsync(ct);
    }

    public async Task<PickingTaskDto> CreatePickingTaskAsync(CreatePickingTaskRequest r, CancellationToken ct)
    {
        Code(r.TaskCode);
        if (r.RequestedQuantity <= 0) throw new InvalidOperationException("Số lượng lấy phải lớn hơn 0.");
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var order = await _db.OutboundOrders.FirstOrDefaultAsync(x => x.Id == r.OutboundOrderId, ct)
            ?? throw new InvalidOperationException("Đơn xuất không tồn tại.");
        if (order.Status is not ("Approved" or "Picking")) throw new InvalidOperationException("Đơn phải được duyệt trước khi tạo nhiệm vụ lấy hàng.");
        var detail = await _db.OutboundOrderDetails.FirstOrDefaultAsync(x => x.OutboundOrderId == r.OutboundOrderId && x.CargoId == r.CargoId, ct)
            ?? throw new InvalidOperationException("Hàng hóa không nằm trong đơn xuất.");
        if (await _db.PickingTasks.AnyAsync(x => x.TaskCode == r.TaskCode.Trim(), ct))
            throw new InvalidOperationException("Mã nhiệm vụ đã tồn tại.");
        if (!await _db.WarehouseLocations.AnyAsync(x => x.Id == r.LocationId && x.IsActive, ct))
            throw new InvalidOperationException("Vị trí lấy hàng không tồn tại hoặc đã ngừng hoạt động.");
        if (await (from detailRow in _db.InventoryCountDetails
                   join countRow in _db.InventoryCounts on detailRow.InventoryCountId equals countRow.Id
                   where detailRow.CargoId == r.CargoId && detailRow.LocationId == r.LocationId && countRow.Status == "Pending"
                   select detailRow.Id).AnyAsync(ct))
            throw new InvalidOperationException("Vị trí hàng hóa đang được kiểm kê, chưa thể tạo nhiệm vụ lấy hàng.");
        var balance = await _db.InventoryBalances.FirstOrDefaultAsync(x => x.CargoId == r.CargoId && x.LocationId == r.LocationId, ct)
            ?? throw new InvalidOperationException("Không có tồn kho tại vị trí được chọn.");
        EnsureBalanceInvariant(balance);
        if (balance.QuantityAvailable < r.RequestedQuantity) throw new InvalidOperationException("Tồn khả dụng tại vị trí không đủ.");
        if (await _db.CargoHolds.AnyAsync(x => x.CargoId == r.CargoId && x.Status == "Active", ct))
            throw new InvalidOperationException("Hàng hóa đang bị giữ.");
        var alreadyPicked = await _db.PickingTasks.Where(x => x.OutboundOrderId == r.OutboundOrderId && x.CargoId == r.CargoId && x.Status == "Completed").SumAsync(x => x.PickedQuantity, ct);
        var pending = await _db.PickingTasks.Where(x => x.OutboundOrderId == r.OutboundOrderId && x.CargoId == r.CargoId && (x.Status != "Completed" && x.Status != "Cancelled")).SumAsync(x => x.RequestedQuantity, ct);
        if (alreadyPicked + pending + r.RequestedQuantity > detail.ApprovedQuantity)
            throw new InvalidOperationException("Tổng số lượng lấy vượt số lượng đã duyệt.");
        balance.QuantityReserved += r.RequestedQuantity; balance.LastUpdatedAt = DateTime.UtcNow;
        var task = new PickingTask { TaskCode = r.TaskCode.Trim(), OutboundOrderId = r.OutboundOrderId,
            CargoId = r.CargoId, LocationId = r.LocationId, RequestedQuantity = r.RequestedQuantity,
            AssignedTo = r.AssignedTo, Notes = Clean(r.Notes) };
        _db.PickingTasks.Add(task); await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return await PickingDtoAsync(task.Id, ct);
    }

    public async Task<PickingTaskDto?> CompletePickingTaskAsync(Guid id, CompletePickingTaskRequest r, Guid? userId, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var task = await _db.PickingTasks.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (task is null) return null;
        if (task.Status != "Pending")
            throw new InvalidOperationException("Chỉ nhiệm vụ lấy hàng đang chờ mới được hoàn tất.");
        if (await (from countDetail in _db.InventoryCountDetails
                   join countHeader in _db.InventoryCounts on countDetail.InventoryCountId equals countHeader.Id
                   where countDetail.CargoId == task.CargoId && countDetail.LocationId == task.LocationId
                       && countHeader.Status == "Pending"
                   select countDetail.Id).AnyAsync(ct))
            throw new InvalidOperationException("Hàng hóa tại vị trí lấy đang được kiểm kê; chưa thể hoàn tất lấy hàng.");
        if (r.PickedQuantity < 0 || r.PickedQuantity > task.RequestedQuantity)
            throw new InvalidOperationException("Số lượng thực lấy không hợp lệ.");
        var orderStatus = await _db.OutboundOrders.Where(x => x.Id == task.OutboundOrderId).Select(x => x.Status).SingleAsync(ct);
        if (orderStatus is not ("Approved" or "Picking"))
            throw new InvalidOperationException("Đơn xuất không còn ở trạng thái cho phép hoàn tất lấy hàng.");
        var balance = await _db.InventoryBalances.FirstOrDefaultAsync(x => x.CargoId == task.CargoId && x.LocationId == task.LocationId, ct)
            ?? throw new InvalidOperationException("Không tìm thấy tồn kho đã giữ.");
        EnsureBalanceInvariant(balance);
        if (balance.QuantityReserved < task.RequestedQuantity || balance.QuantityOnHand < r.PickedQuantity)
            throw new InvalidOperationException("Số lượng tồn kho đã giữ không còn khớp với nhiệm vụ lấy hàng.");
        var unpickedQuantity = task.RequestedQuantity - r.PickedQuantity;
        balance.QuantityReserved -= unpickedQuantity;
        balance.LastUpdatedAt = DateTime.UtcNow;
        task.PickedQuantity = r.PickedQuantity; task.Status = "Completed";
        task.StartedAt ??= DateTime.UtcNow;
        task.CompletedBy = userId; task.CompletedAt = DateTime.UtcNow; task.Notes = Clean(r.Notes) ?? task.Notes;
        // ReleasedQuantity is finalized only when the order is actually released.
        // Picking completion records the picked quantity on the task; it is not yet an outbound movement.
        await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return await PickingDtoAsync(id, ct);
    }

    public async Task<PickingTaskDto?> CancelPickingTaskAsync(Guid id, Guid? userId, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var task = await _db.PickingTasks.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (task is null) return null;
        if (task.Status != "Pending")
            throw new InvalidOperationException("Chỉ nhiệm vụ lấy hàng đang chờ mới được hủy.");
        var orderStatus = await _db.OutboundOrders.Where(x => x.Id == task.OutboundOrderId)
            .Select(x => x.Status).SingleAsync(ct);
        if (orderStatus is not ("Approved" or "Picking"))
            throw new InvalidOperationException("Đơn xuất không còn ở trạng thái cho phép hủy nhiệm vụ.");
        var balance = await _db.InventoryBalances.FirstOrDefaultAsync(
            x => x.CargoId == task.CargoId && x.LocationId == task.LocationId, ct)
            ?? throw new InvalidOperationException("Không tìm thấy tồn kho đã giữ.");
        EnsureBalanceInvariant(balance);
        balance.QuantityReserved -= task.RequestedQuantity;
        if (balance.QuantityReserved < 0)
            throw new InvalidOperationException("Dữ liệu giữ tồn kho không hợp lệ.");
        balance.LastUpdatedAt = DateTime.UtcNow;
        task.Status = "Cancelled";
        task.CompletedBy = userId;
        task.CompletedAt = DateTime.UtcNow;
        task.Notes = Clean("Đã hủy nhiệm vụ lấy hàng." + (string.IsNullOrWhiteSpace(task.Notes) ? "" : " " + task.Notes));
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await PickingDtoAsync(id, ct);
    }

    public async Task<IReadOnlyList<OutboundInspectionDto>> GetInspectionsAsync(Guid? orderId, CancellationToken ct)
    {
        var q = _db.OutboundInspections.AsNoTracking().AsQueryable();
        if (orderId.HasValue) q = q.Where(x => x.OutboundOrderId == orderId.Value);
        return await q.OrderByDescending(x => x.CreatedAt).Select(x => new OutboundInspectionDto(x.Id, x.InspectionCode,
            x.OutboundOrderId, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.ExpectedQuantity, x.ActualQuantity, x.Condition, x.IsPassed, x.Status, x.InspectedBy, x.InspectedAt, x.Notes)).ToListAsync(ct);
    }

    public async Task<OutboundInspectionDto> CreateInspectionAsync(CreateOutboundInspectionRequest r, Guid? userId, CancellationToken ct)
    {
        Code(r.InspectionCode);
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (r.ExpectedQuantity < 0 || r.ActualQuantity < 0 || string.IsNullOrWhiteSpace(r.Condition))
            throw new InvalidOperationException("Thông tin kiểm tra không hợp lệ.");
        var order = await _db.OutboundOrders.FirstOrDefaultAsync(x => x.Id == r.OutboundOrderId, ct)
            ?? throw new InvalidOperationException("Đơn xuất không tồn tại.");
        if (order.Status is not ("Approved" or "Picking"))
            throw new InvalidOperationException("Chỉ được kiểm tra hàng trong đơn đã duyệt hoặc đang lấy hàng.");
        var orderDetail = await _db.OutboundOrderDetails.FirstOrDefaultAsync(
            x => x.OutboundOrderId == r.OutboundOrderId && x.CargoId == r.CargoId, ct)
            ?? throw new InvalidOperationException("Hàng hóa không thuộc đơn xuất.");
        if (r.ExpectedQuantity != orderDetail.ApprovedQuantity)
            throw new InvalidOperationException("Số lượng dự kiến kiểm tra phải khớp số lượng đã duyệt.");
        if (r.ActualQuantity > r.ExpectedQuantity)
            throw new InvalidOperationException("Số lượng thực tế không được vượt số lượng dự kiến.");
        if (await _db.OutboundInspections.AnyAsync(x => x.InspectionCode == r.InspectionCode.Trim(), ct))
            throw new InvalidOperationException("Mã kiểm tra đã tồn tại.");
        var e = new OutboundInspection { InspectionCode = r.InspectionCode.Trim(), OutboundOrderId = r.OutboundOrderId,
            CargoId = r.CargoId, ExpectedQuantity = r.ExpectedQuantity, ActualQuantity = r.ActualQuantity,
            Condition = r.Condition.Trim(), IsPassed = r.IsPassed && r.ExpectedQuantity == r.ActualQuantity,
            Status = "Completed", InspectedBy = userId, InspectedAt = DateTime.UtcNow, Notes = Clean(r.Notes) };
        _db.OutboundInspections.Add(e); await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await InspectionDtoAsync(e.Id, ct);
    }

    public async Task<IReadOnlyList<ReleaseCheckDto>> GetReleaseChecksAsync(Guid? orderId, CancellationToken ct)
    {
        var q = _db.CargoReleaseChecks.AsNoTracking().AsQueryable();
        if (orderId.HasValue) q = q.Where(x => x.OutboundOrderId == orderId.Value);
        return await q.OrderByDescending(x => x.CreatedAt).Select(x => new ReleaseCheckDto(x.Id, x.CheckCode,
            x.OutboundOrderId, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.CustomsCleared, x.DocumentsVerified, x.PaymentCompleted, x.CargoNotOnHold, (x.CustomsCleared && x.DocumentsVerified && x.PaymentCompleted && x.CargoNotOnHold),
            x.Status, x.CheckedBy, x.CheckedAt, x.Notes)).ToListAsync(ct);
    }

    public async Task<ReleaseCheckDto> CreateReleaseCheckAsync(CreateReleaseCheckRequest r, Guid? userId, CancellationToken ct)
    {
        Code(r.CheckCode);
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var order = await _db.OutboundOrders.FirstOrDefaultAsync(x => x.Id == r.OutboundOrderId, ct)
            ?? throw new InvalidOperationException("Đơn xuất không tồn tại.");
        if (order.Status is not ("Approved" or "Picking" or "Inspected"))
            throw new InvalidOperationException("Chỉ được kiểm tra điều kiện giải phóng trước khi đơn chuyển sang chờ giải phóng.");
        if (!await _db.OutboundOrderDetails.AnyAsync(x => x.OutboundOrderId == r.OutboundOrderId && x.CargoId == r.CargoId, ct))
            throw new InvalidOperationException("Hàng hóa không thuộc đơn xuất.");
        if (await _db.CargoReleaseChecks.AnyAsync(x => x.CheckCode == r.CheckCode.Trim(), ct))
            throw new InvalidOperationException("Mã kiểm tra giải phóng đã tồn tại.");
        var notHeld = !await _db.CargoHolds.AnyAsync(x => x.CargoId == r.CargoId && x.Status == "Active", ct);
        var e = new CargoReleaseCheck { CheckCode = r.CheckCode.Trim(), OutboundOrderId = r.OutboundOrderId,
            CargoId = r.CargoId, CustomsCleared = r.CustomsCleared, DocumentsVerified = r.DocumentsVerified,
            PaymentCompleted = r.PaymentCompleted, CargoNotOnHold = notHeld,
            Status = r.CustomsCleared && r.DocumentsVerified && r.PaymentCompleted && notHeld ? "Passed" : "Blocked",
            CheckedBy = userId, CheckedAt = DateTime.UtcNow, Notes = Clean(r.Notes) };
        _db.CargoReleaseChecks.Add(e); await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ReleaseDtoAsync(e.Id, ct);
    }

    public async Task<CargoHandoverDto> CreateHandoverAsync(CreateCargoHandoverRequest r, Guid? userId, CancellationToken ct)
    {
        Code(r.HandoverCode);
        if (string.IsNullOrWhiteSpace(r.RecipientName)) throw new InvalidOperationException("Tên người nhận không được để trống.");
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var order = await _db.OutboundOrders.FirstOrDefaultAsync(x => x.Id == r.OutboundOrderId, ct)
            ?? throw new InvalidOperationException("Đơn xuất không tồn tại.");
        if (order.Status != "Released") throw new InvalidOperationException("Chỉ bàn giao sau khi đơn đã được giải phóng.");
        if (await _db.CargoHandovers.AnyAsync(x => x.OutboundOrderId == r.OutboundOrderId, ct))
            throw new InvalidOperationException("Đơn xuất đã có biên bản bàn giao.");
        if (await _db.CargoHandovers.AnyAsync(x => x.HandoverCode == r.HandoverCode.Trim(), ct))
            throw new InvalidOperationException("Mã bàn giao đã tồn tại.");
        var e = new CargoHandover { HandoverCode = r.HandoverCode.Trim(), OutboundOrderId = r.OutboundOrderId,
            RecipientName = r.RecipientName.Trim(), RecipientPhone = Clean(r.RecipientPhone),
            VehicleNumber = Clean(r.VehicleNumber), DriverName = Clean(r.DriverName),
            SignatureReference = Clean(r.SignatureReference), Notes = Clean(r.Notes),
            HandoverDate = DateTime.UtcNow, Status = "Completed", HandedOverBy = userId };
        _db.CargoHandovers.Add(e); await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToHandoverDto(e);
    }

    public async Task<IReadOnlyList<CargoHandoverDto>> GetHandoversAsync(Guid? orderId, CancellationToken ct)
    {
        var q = _db.CargoHandovers.AsNoTracking().AsQueryable();
        if (orderId.HasValue) q = q.Where(x => x.OutboundOrderId == orderId.Value);
        return await q.OrderByDescending(x => x.CreatedAt).Select(x => new CargoHandoverDto(x.Id,
            x.HandoverCode, x.OutboundOrderId, x.RecipientName, x.RecipientPhone, x.VehicleNumber,
            x.DriverName, x.HandoverDate, x.Status, x.HandedOverBy, x.SignatureReference, x.Notes)).ToListAsync(ct);
    }

    private async Task<OutboundOrderDto> OrderDtoAsync(Guid id, CancellationToken ct)
    {
        var order = await _db.OutboundOrders.AsNoTracking().Where(x => x.Id == id).Select(x => new {
            x.Id, x.OrderCode, x.CustomerId, CustomerName = _db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.CompanyName).FirstOrDefault() ?? "",
            x.ReferenceNumber, x.RequestedDate, x.PlannedReleaseDate, x.ActualReleaseDate, x.Status, x.Notes, x.CreatedAt }).SingleAsync(ct);
        var lines = await _db.OutboundOrderDetails.AsNoTracking().Where(x => x.OutboundOrderId == id)
            .Select(x => new OutboundOrderLineDto(x.Id, x.CargoId,
                _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
                _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoName).FirstOrDefault() ?? "",
                x.RequestedQuantity, x.ApprovedQuantity, x.ReleasedQuantity, x.Unit, x.Notes)).ToListAsync(ct);
        return new(order.Id, order.OrderCode, order.CustomerId, order.CustomerName, order.ReferenceNumber,
            order.RequestedDate, order.PlannedReleaseDate, order.ActualReleaseDate, order.Status, order.Notes, lines, order.CreatedAt);
    }
    private Task<PickingTaskDto> PickingDtoAsync(Guid id, CancellationToken ct) =>
        _db.PickingTasks.Where(x => x.Id == id).Select(x => new PickingTaskDto(x.Id, x.TaskCode,
            x.OutboundOrderId, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.LocationId, _db.WarehouseLocations.Where(l => l.Id == x.LocationId).Select(l => l.LocationCode).FirstOrDefault() ?? "",
            x.RequestedQuantity, x.PickedQuantity, x.Status, x.AssignedTo, x.CompletedBy, x.StartedAt, x.CompletedAt, x.Notes)).SingleAsync(ct);
    private Task<OutboundInspectionDto> InspectionDtoAsync(Guid id, CancellationToken ct) =>
        _db.OutboundInspections.Where(x => x.Id == id).Select(x => new OutboundInspectionDto(x.Id, x.InspectionCode,
            x.OutboundOrderId, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.ExpectedQuantity, x.ActualQuantity, x.Condition, x.IsPassed, x.Status, x.InspectedBy, x.InspectedAt, x.Notes)).SingleAsync(ct);
    private Task<ReleaseCheckDto> ReleaseDtoAsync(Guid id, CancellationToken ct) =>
        _db.CargoReleaseChecks.Where(x => x.Id == id).Select(x => new ReleaseCheckDto(x.Id, x.CheckCode,
            x.OutboundOrderId, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.CustomsCleared, x.DocumentsVerified, x.PaymentCompleted, x.CargoNotOnHold, x.IsReleased,
            x.Status, x.CheckedBy, x.CheckedAt, x.Notes)).SingleAsync(ct);
    private static CargoHandoverDto ToHandoverDto(CargoHandover x) => new(x.Id, x.HandoverCode,
        x.OutboundOrderId, x.RecipientName, x.RecipientPhone, x.VehicleNumber, x.DriverName,
        x.HandoverDate, x.Status, x.HandedOverBy, x.SignatureReference, x.Notes);
    private static void EnsureBalanceInvariant(InventoryBalance balance)
    {
        if (balance.QuantityOnHand < 0 || balance.QuantityReserved < 0 ||
            balance.QuantityReserved > balance.QuantityOnHand)
            throw new InvalidOperationException("Dữ liệu tồn kho không hợp lệ: số lượng giữ chỗ phải nằm trong khoảng từ 0 đến tồn thực tế.");
    }

    private static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    private static void Code(string? x) { if (string.IsNullOrWhiteSpace(x) || x.Trim().Length > 50) throw new InvalidOperationException("Mã bắt buộc và tối đa 50 ký tự."); }
}
