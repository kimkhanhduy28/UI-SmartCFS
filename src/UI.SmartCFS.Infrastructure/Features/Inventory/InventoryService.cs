using System.Data;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Inventory.DTOs;
using UI.SmartCFS.Application.Features.Inventory.Interfaces;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Inventory;

public sealed class InventoryService : IInventoryService
{
    private readonly AppDbContext _db;
    public InventoryService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<InventoryBalanceDto>> GetBalancesAsync(Guid? locationId, Guid? cargoId, CancellationToken ct)
    {
        var q = _db.InventoryBalances.AsNoTracking().AsQueryable();
        if (locationId.HasValue) q = q.Where(x => x.LocationId == locationId.Value);
        if (cargoId.HasValue) q = q.Where(x => x.CargoId == cargoId.Value);
        return await q.OrderBy(x => x.LocationId).ThenBy(x => x.CargoId)
            .Select(x => new InventoryBalanceDto(x.Id, x.CargoId,
                _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
                _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoName).FirstOrDefault() ?? "",
                x.LocationId, _db.WarehouseLocations.Where(l => l.Id == x.LocationId).Select(l => l.LocationCode).FirstOrDefault() ?? "",
                x.QuantityOnHand, x.QuantityReserved, x.QuantityOnHand - x.QuantityReserved, x.Status, x.LastUpdatedAt)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<InventoryMovementDto>> GetMovementsAsync(Guid? cargoId, DateTime? from, DateTime? to, CancellationToken ct)
    {
        if (from.HasValue && to.HasValue && from > to)
            throw new InvalidOperationException("Ngày bắt đầu không được sau ngày kết thúc.");
        var q = _db.InventoryMovements.AsNoTracking().AsQueryable();
        if (cargoId.HasValue) q = q.Where(x => x.CargoId == cargoId.Value);
        if (from.HasValue) q = q.Where(x => x.MovementDate >= from.Value);
        if (to.HasValue) q = q.Where(x => x.MovementDate <= to.Value);
        return await q.OrderByDescending(x => x.MovementDate).Select(x => new InventoryMovementDto(
            x.Id, x.CargoId, _db.Cargoes.Where(c => c.Id == x.CargoId).Select(c => c.CargoCode).FirstOrDefault() ?? "",
            x.FromLocationId, x.FromLocationId == null ? null : _db.WarehouseLocations.Where(l => l.Id == x.FromLocationId).Select(l => l.LocationCode).FirstOrDefault(),
            x.ToLocationId, x.ToLocationId == null ? null : _db.WarehouseLocations.Where(l => l.Id == x.ToLocationId).Select(l => l.LocationCode).FirstOrDefault(),
            x.MovementType, x.Quantity, x.ReferenceCode, x.Notes, x.PerformedBy, x.MovementDate)).ToListAsync(ct);
    }

    public async Task<InventoryMovementDto> CreateMovementAsync(CreateInventoryMovementRequest r, Guid? userId, CancellationToken ct)
    {
        var type = r.MovementType?.Trim().ToUpperInvariant();
        if (r.Quantity <= 0) throw new InvalidOperationException("Số lượng xuất/nhập phải lớn hơn 0.");
        if (type is not ("IN" or "OUT" or "TRANSFER"))
            throw new InvalidOperationException("Loại giao dịch chỉ nhận IN, OUT hoặc TRANSFER.");
        if (type == "IN" && (r.FromLocationId.HasValue || !r.ToLocationId.HasValue))
            throw new InvalidOperationException("Giao dịch IN chỉ được khai báo vị trí đích.");
        if (type == "OUT" && (!r.FromLocationId.HasValue || r.ToLocationId.HasValue))
            throw new InvalidOperationException("Giao dịch OUT chỉ được khai báo vị trí nguồn.");
        if (type == "TRANSFER" && (!r.FromLocationId.HasValue || !r.ToLocationId.HasValue || r.FromLocationId == r.ToLocationId))
            throw new InvalidOperationException("TRANSFER cần hai vị trí khác nhau.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var cargo = await _db.Cargoes.FirstOrDefaultAsync(x => x.Id == r.CargoId, ct)
            ?? throw new InvalidOperationException("Hàng hóa không tồn tại.");
        if (await _db.CargoHolds.AnyAsync(x => x.CargoId == r.CargoId && x.Status == "Active", ct))
            throw new InvalidOperationException("Hàng hóa đang bị giữ (Cargo Hold), không thể điều chuyển.");
        var affectedLocations = new[] { r.FromLocationId, r.ToLocationId }
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        var hasPendingCount = await (
            from detail in _db.InventoryCountDetails
            join count in _db.InventoryCounts on detail.InventoryCountId equals count.Id
            where detail.CargoId == r.CargoId && affectedLocations.Contains(detail.LocationId)
                && count.Status == "Pending"
            select detail.Id).AnyAsync(ct);
        if (hasPendingCount)
            throw new InvalidOperationException("Hàng hóa tại vị trí này đang được kiểm kê; không thể phát sinh giao dịch cho đến khi phiếu được duyệt.");
        if (r.FromLocationId.HasValue && !await _db.WarehouseLocations.AnyAsync(x => x.Id == r.FromLocationId && x.IsActive, ct))
            throw new InvalidOperationException("Vị trí nguồn không tồn tại hoặc đã ngừng hoạt động.");
        if (r.ToLocationId.HasValue && !await _db.WarehouseLocations.AnyAsync(x => x.Id == r.ToLocationId && x.IsActive, ct))
            throw new InvalidOperationException("Vị trí đích không tồn tại hoặc đã ngừng hoạt động.");

        if (r.ToLocationId.HasValue)
        {
            var target = await _db.WarehouseLocations.AsNoTracking()
                .Where(x => x.Id == r.ToLocationId.Value)
                .Select(x => new { x.MaxWeight, x.MaxVolume })
                .SingleAsync(ct);
            var occupied = await (from balance in _db.InventoryBalances.AsNoTracking()
                                  join item in _db.Cargoes.AsNoTracking() on balance.CargoId equals item.Id
                                  where balance.LocationId == r.ToLocationId.Value
                                  select new
                                  {
                                      Weight = item.Quantity > 0 ? (item.GrossWeight ?? 0m) / item.Quantity * balance.QuantityOnHand : 0m,
                                      Volume = item.Quantity > 0 ? (item.Volume ?? 0m) / item.Quantity * balance.QuantityOnHand : 0m
                                  }).ToListAsync(ct);
            var incomingWeight = cargo.Quantity > 0 ? (cargo.GrossWeight ?? 0m) / cargo.Quantity * r.Quantity : 0m;
            var incomingVolume = cargo.Quantity > 0 ? (cargo.Volume ?? 0m) / cargo.Quantity * r.Quantity : 0m;
            var currentWeight = occupied.Sum(x => x.Weight);
            var currentVolume = occupied.Sum(x => x.Volume);
            if (target.MaxWeight.HasValue && currentWeight + incomingWeight > target.MaxWeight.Value)
                throw new InvalidOperationException("Vượt quá sức chứa trọng lượng tối đa của vị trí đích.");
            if (target.MaxVolume.HasValue && currentVolume + incomingVolume > target.MaxVolume.Value)
                throw new InvalidOperationException("Vượt quá sức chứa thể tích tối đa của vị trí đích.");
        }

        InventoryBalance? source = null;
        if (r.FromLocationId.HasValue)
        {
            source = await _db.InventoryBalances.FirstOrDefaultAsync(
                x => x.CargoId == r.CargoId && x.LocationId == r.FromLocationId.Value, ct);
            if (source is null || source.QuantityAvailable < r.Quantity)
                throw new InvalidOperationException("Tồn kho khả dụng tại vị trí nguồn không đủ.");
        }

        InventoryBalance? destination = null;
        if (r.ToLocationId.HasValue)
        {
            destination = await _db.InventoryBalances.FirstOrDefaultAsync(
                x => x.CargoId == r.CargoId && x.LocationId == r.ToLocationId.Value, ct);
        }

        if (source is not null)
        {
            source.QuantityOnHand -= r.Quantity;
            source.LastUpdatedAt = DateTime.UtcNow;
            if (source.QuantityOnHand == 0) source.Status = "Empty";
        }
        if (r.ToLocationId.HasValue)
        {
            if (destination is null)
            {
                destination = new InventoryBalance { CargoId = r.CargoId, LocationId = r.ToLocationId.Value,
                    QuantityOnHand = r.Quantity, Status = "Available" };
                _db.InventoryBalances.Add(destination);
            }
            else
            {
                destination.QuantityOnHand += r.Quantity;
                destination.LastUpdatedAt = DateTime.UtcNow;
                destination.Status = "Available";
            }
        }

        var movement = new InventoryMovement { CargoId = cargo.Id, FromLocationId = r.FromLocationId,
            ToLocationId = r.ToLocationId, MovementType = type!, Quantity = r.Quantity,
            ReferenceCode = Clean(r.ReferenceCode), Notes = Clean(r.Notes), PerformedBy = userId,
            MovementDate = DateTime.UtcNow };
        _db.InventoryMovements.Add(movement);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await _db.InventoryMovements.AsNoTracking().Where(x => x.Id == movement.Id)
            .Select(x => new InventoryMovementDto(x.Id, x.CargoId, cargo.CargoCode,
                x.FromLocationId, x.FromLocationId == null ? null : _db.WarehouseLocations.Where(l => l.Id == x.FromLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                x.ToLocationId, x.ToLocationId == null ? null : _db.WarehouseLocations.Where(l => l.Id == x.ToLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                x.MovementType, x.Quantity, x.ReferenceCode, x.Notes, x.PerformedBy, x.MovementDate)).SingleAsync(ct);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
