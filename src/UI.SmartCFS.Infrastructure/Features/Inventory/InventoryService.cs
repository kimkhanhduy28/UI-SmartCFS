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

    public async Task<IReadOnlyList<InventoryMovementDto>> GetMovementsAsync(
        Guid? cargoId, DateTime? from, DateTime? to, CancellationToken ct,
        string? movementType = null, Guid? locationId = null, string? referenceCode = null)
    {
        if (from.HasValue && to.HasValue && from > to)
            throw new InvalidOperationException("Ngày bắt đầu không được sau ngày kết thúc.");

        var q = _db.InventoryMovements.AsNoTracking().AsQueryable();
        if (cargoId.HasValue) q = q.Where(x => x.CargoId == cargoId.Value);
        if (from.HasValue) q = q.Where(x => x.MovementDate >= from.Value);
        if (to.HasValue) q = q.Where(x => x.MovementDate <= to.Value);

        var normalizedType = movementType?.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(normalizedType))
        {
            if (normalizedType is not ("IN" or "OUT" or "TRANSFER" or "ADJUSTMENT"))
                throw new InvalidOperationException("Loại giao dịch không hợp lệ.");
            q = q.Where(x => x.MovementType == normalizedType);
        }

        if (locationId.HasValue)
            q = q.Where(x => x.FromLocationId == locationId.Value || x.ToLocationId == locationId.Value);

        var reference = referenceCode?.Trim();
        if (!string.IsNullOrWhiteSpace(reference))
            q = q.Where(x => x.ReferenceCode != null && x.ReferenceCode.Contains(reference));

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
            if (source is null)
                throw new InvalidOperationException("Không có tồn kho tại vị trí nguồn.");
            EnsureBalanceInvariant(source);
            if (source.QuantityAvailable < r.Quantity)
                throw new InvalidOperationException("Tồn kho khả dụng tại vị trí nguồn không đủ.");
        }

        InventoryBalance? destination = null;
        if (r.ToLocationId.HasValue)
        {
            destination = await _db.InventoryBalances.FirstOrDefaultAsync(
                x => x.CargoId == r.CargoId && x.LocationId == r.ToLocationId.Value, ct);
            if (destination is not null) EnsureBalanceInvariant(destination);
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


    public async Task<InventorySummaryDto> GetSummaryAsync(Guid? warehouseId, CancellationToken ct)
    {
        var locationsQuery = from location in _db.WarehouseLocations.AsNoTracking()
                             join zone in _db.WarehouseZones.AsNoTracking() on location.ZoneId equals zone.Id
                             join warehouse in _db.Warehouses.AsNoTracking() on zone.WarehouseId equals warehouse.Id
                             where !warehouseId.HasValue || warehouse.Id == warehouseId.Value
                             select new
                             {
                                 Location = location,
                                 WarehouseId = warehouse.Id,
                                 WarehouseCode = warehouse.WarehouseCode,
                                 WarehouseName = warehouse.WarehouseName
                             };
        var locations = await locationsQuery.ToListAsync(ct);
        var locationIds = locations.Select(x => x.Location.Id).ToArray();
        var stock = await (from balance in _db.InventoryBalances.AsNoTracking()
                           join cargoItem in _db.Cargoes.AsNoTracking() on balance.CargoId equals cargoItem.Id
                           where locationIds.Contains(balance.LocationId)
                           select new
                           {
                               balance.LocationId,
                               balance.QuantityOnHand,
                               balance.QuantityReserved,
                               Weight = cargoItem.Quantity > 0 ? (cargoItem.GrossWeight ?? 0m) / cargoItem.Quantity * balance.QuantityOnHand : 0m,
                               Volume = cargoItem.Quantity > 0 ? (cargoItem.Volume ?? 0m) / cargoItem.Quantity * balance.QuantityOnHand : 0m
                           }).ToListAsync(ct);
        var stockByLocation = stock.ToLookup(x => x.LocationId);
        var locationSummaries = locations.Select(x =>
        {
            var rows = stockByLocation[x.Location.Id];
            var onHand = rows.Sum(s => s.QuantityOnHand);
            var reserved = rows.Sum(s => s.QuantityReserved);
            var weight = rows.Sum(s => s.Weight);
            var volume = rows.Sum(s => s.Volume);
            var maxWeight = x.Location.MaxWeight;
            var maxVolume = x.Location.MaxVolume;
            return new InventoryLocationCapacityDto(x.Location.Id, x.Location.LocationCode,
                x.WarehouseCode, x.WarehouseName, onHand, reserved, onHand - reserved, weight,
                maxWeight, maxWeight is > 0 ? Math.Round(weight / maxWeight.Value * 100m, 2) : null,
                volume, maxVolume, maxVolume is > 0 ? Math.Round(volume / maxVolume.Value * 100m, 2) : null);
        }).ToList();
        var summariesByWarehouse = locationSummaries.ToLookup(x => x.WarehouseCode);
        var warehouses = locations.GroupBy(x => new { x.WarehouseId, x.WarehouseCode, x.WarehouseName })
            .Select(group =>
            {
                var rows = summariesByWarehouse[group.Key.WarehouseCode].ToList();
                return new InventoryWarehouseSummaryDto(group.Key.WarehouseId, group.Key.WarehouseCode,
                    group.Key.WarehouseName, rows.Count, rows.Count(x => x.QuantityOnHand > 0),
                    rows.Sum(x => x.QuantityOnHand), rows.Sum(x => x.QuantityReserved),
                    rows.Sum(x => x.QuantityAvailable), rows.Sum(x => x.OccupiedWeight),
                    rows.Sum(x => x.OccupiedVolume), rows);
            }).OrderBy(x => x.WarehouseCode).ToList();
        return new InventorySummaryDto(locationSummaries.Count,
            locationSummaries.Count(x => x.QuantityOnHand > 0),
            locationSummaries.Sum(x => x.QuantityOnHand),
            locationSummaries.Sum(x => x.QuantityReserved),
            locationSummaries.Sum(x => x.QuantityAvailable), warehouses);
    }

    private static void EnsureBalanceInvariant(InventoryBalance balance)
    {
        if (balance.QuantityOnHand < 0 || balance.QuantityReserved < 0 ||
            balance.QuantityReserved > balance.QuantityOnHand)
            throw new InvalidOperationException("Dữ liệu tồn kho không hợp lệ: số lượng giữ chỗ phải nằm trong khoảng từ 0 đến tồn thực tế.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
