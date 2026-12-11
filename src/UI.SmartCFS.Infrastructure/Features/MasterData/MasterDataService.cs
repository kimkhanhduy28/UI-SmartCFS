using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.MasterData.DTOs;
using UI.SmartCFS.Application.Features.MasterData.Interfaces;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.MasterData;

public sealed class MasterDataService : IMasterDataService
{
    private readonly AppDbContext _db;

    public MasterDataService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken ct) =>
        await _db.Customers.AsNoTracking().OrderBy(x => x.CustomerCode)
            .Select(x => new CustomerDto(x.Id, x.CustomerCode, x.CompanyName, x.TaxCode,
                x.ContactPerson, x.Email, x.PhoneNumber, x.Address, x.IsActive)).ToListAsync(ct);

    public async Task<CustomerDto> CreateCustomerAsync(CreateCustomerRequest r, CancellationToken ct)
    {
        ValidateCodeAndName(r.CustomerCode, r.CompanyName);
        var code = r.CustomerCode.Trim();
        if (await _db.Customers.AnyAsync(x => x.CustomerCode == code, ct))
            throw new InvalidOperationException("Mã khách hàng đã tồn tại.");
        var e = new Customer { CustomerCode = code, CompanyName = r.CompanyName.Trim(),
            TaxCode = Clean(r.TaxCode), ContactPerson = Clean(r.ContactPerson), Email = Clean(r.Email),
            PhoneNumber = Clean(r.PhoneNumber), Address = Clean(r.Address) };
        _db.Customers.Add(e); await _db.SaveChangesAsync(ct);
        return ToDto(e);
    }

    public async Task<CustomerDto?> UpdateCustomerAsync(Guid id, UpdateCustomerRequest r, CancellationToken ct)
    {
        ValidateCodeAndName(r.CustomerCode, r.CompanyName);
        var e = await _db.Customers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        var code = r.CustomerCode.Trim();
        if (await _db.Customers.AnyAsync(x => x.Id != id && x.CustomerCode == code, ct))
            throw new InvalidOperationException("Mã khách hàng đã tồn tại.");
        e.CustomerCode = code; e.CompanyName = r.CompanyName.Trim(); e.TaxCode = Clean(r.TaxCode);
        e.ContactPerson = Clean(r.ContactPerson); e.Email = Clean(r.Email); e.PhoneNumber = Clean(r.PhoneNumber);
        e.Address = Clean(r.Address); e.IsActive = r.IsActive; e.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct); return ToDto(e);
    }

    public async Task<bool> DeleteCustomerAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.Customers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        // A shipment is the root of the inbound workflow. Its cargo, receipts,
        // inspections and shipment-linked documents must retain the customer
        // reference for operational traceability, even before billing/outbound exists.
        if (await _db.Shipments.AnyAsync(x => x.CustomerId == id, ct) ||
            await _db.OutboundOrders.AnyAsync(x => x.CustomerId == id, ct) ||
            await _db.ServiceCharges.AnyAsync(x => x.CustomerId == id, ct) ||
            await _db.Invoices.AnyAsync(x => x.CustomerId == id, ct))
            throw new InvalidOperationException("Khách hàng đã phát sinh lô hàng hoặc nghiệp vụ liên quan. Hãy ngừng hoạt động thay vì xóa.");
        _db.Customers.Remove(e); await _db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<WarehouseDto>> GetWarehousesAsync(CancellationToken ct) =>
        await _db.Warehouses.AsNoTracking().OrderBy(x => x.WarehouseCode)
            .Select(x => new WarehouseDto(x.Id, x.WarehouseCode, x.WarehouseName, x.Address,
                x.Description, x.TotalArea, x.IsActive)).ToListAsync(ct);

    public async Task<WarehouseDto> CreateWarehouseAsync(CreateWarehouseRequest r, CancellationToken ct)
    {
        ValidateCodeAndName(r.WarehouseCode, r.WarehouseName);
        if (r.TotalArea < 0) throw new InvalidOperationException("Diện tích không được âm.");
        var code = r.WarehouseCode.Trim();
        if (await _db.Warehouses.AnyAsync(x => x.WarehouseCode == code, ct))
            throw new InvalidOperationException("Mã kho đã tồn tại.");
        var e = new Warehouse { WarehouseCode = code, WarehouseName = r.WarehouseName.Trim(),
            Address = Clean(r.Address), Description = Clean(r.Description), TotalArea = r.TotalArea };
        _db.Warehouses.Add(e); await _db.SaveChangesAsync(ct); return ToDto(e);
    }

    public async Task<WarehouseDto?> UpdateWarehouseAsync(Guid id, UpdateWarehouseRequest r, CancellationToken ct)
    {
        ValidateCodeAndName(r.WarehouseCode, r.WarehouseName);
        if (r.TotalArea < 0) throw new InvalidOperationException("Diện tích không được âm.");
        var e = await _db.Warehouses.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        var code = r.WarehouseCode.Trim();
        if (await _db.Warehouses.AnyAsync(x => x.Id != id && x.WarehouseCode == code, ct))
            throw new InvalidOperationException("Mã kho đã tồn tại.");
        if (!r.IsActive && await _db.WarehouseZones.AnyAsync(x => x.WarehouseId == id && x.IsActive, ct))
            throw new InvalidOperationException("Hãy ngừng hoạt động các khu vực và vị trí trước khi ngừng kho.");
        e.WarehouseCode = code; e.WarehouseName = r.WarehouseName.Trim(); e.Address = Clean(r.Address);
        e.Description = Clean(r.Description); e.TotalArea = r.TotalArea; e.IsActive = r.IsActive;
        e.UpdatedAt = DateTime.UtcNow; await _db.SaveChangesAsync(ct); return ToDto(e);
    }

    public async Task<bool> DeleteWarehouseAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.Warehouses.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        if (await _db.WarehouseZones.AnyAsync(x => x.WarehouseId == id, ct) ||
            await _db.InventoryCounts.AnyAsync(x => x.WarehouseId == id, ct) ||
            await _db.AIAlerts.AnyAsync(x => x.RelatedWarehouseId == id, ct))
            throw new InvalidOperationException("Kho đã có dữ liệu liên quan. Hãy ngừng hoạt động thay vì xóa.");
        _db.Warehouses.Remove(e); await _db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<WarehouseZoneDto>> GetWarehouseZonesAsync(Guid? warehouseId, CancellationToken ct)
    {
        var q = _db.WarehouseZones.AsNoTracking().Include(x => x.Warehouse).AsQueryable();
        if (warehouseId.HasValue) q = q.Where(x => x.WarehouseId == warehouseId.Value);
        return await q.OrderBy(x => x.Warehouse.WarehouseCode).ThenBy(x => x.ZoneCode)
            .Select(x => new WarehouseZoneDto(x.Id, x.WarehouseId, x.Warehouse.WarehouseCode,
                x.ZoneCode, x.ZoneName, x.Description, x.IsActive)).ToListAsync(ct);
    }

    public async Task<WarehouseZoneDto> CreateWarehouseZoneAsync(CreateWarehouseZoneRequest r, CancellationToken ct)
    {
        ValidateCodeAndName(r.ZoneCode, r.ZoneName);
        if (!await _db.Warehouses.AnyAsync(x => x.Id == r.WarehouseId && x.IsActive, ct))
            throw new InvalidOperationException("Kho không tồn tại hoặc đã ngừng hoạt động.");
        var code = r.ZoneCode.Trim();
        if (await _db.WarehouseZones.AnyAsync(x => x.WarehouseId == r.WarehouseId && x.ZoneCode == code, ct))
            throw new InvalidOperationException("Mã khu vực đã tồn tại trong kho.");
        var e = new WarehouseZone { WarehouseId = r.WarehouseId, ZoneCode = code,
            ZoneName = r.ZoneName.Trim(), Description = Clean(r.Description) };
        _db.WarehouseZones.Add(e); await _db.SaveChangesAsync(ct);
        return await GetZoneDtoAsync(e.Id, ct);
    }

    public async Task<WarehouseZoneDto?> UpdateWarehouseZoneAsync(Guid id, UpdateWarehouseZoneRequest r, CancellationToken ct)
    {
        ValidateCodeAndName(r.ZoneCode, r.ZoneName);
        var e = await _db.WarehouseZones.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        if (!await _db.Warehouses.AnyAsync(x => x.Id == r.WarehouseId && (!r.IsActive || x.IsActive), ct))
            throw new InvalidOperationException("Không thể kích hoạt khu vực trong kho đã ngừng hoạt động.");
        if (e.WarehouseId != r.WarehouseId && await _db.WarehouseLocations.AnyAsync(x => x.ZoneId == id, ct))
            throw new InvalidOperationException("Không thể chuyển khu vực sang kho khác khi đã có vị trí; hãy tạo khu vực mới.");
        var code = r.ZoneCode.Trim();
        if (await _db.WarehouseZones.AnyAsync(x => x.Id != id && x.WarehouseId == r.WarehouseId && x.ZoneCode == code, ct))
            throw new InvalidOperationException("Mã khu vực đã tồn tại trong kho.");
        e.WarehouseId = r.WarehouseId; e.ZoneCode = code; e.ZoneName = r.ZoneName.Trim();
        if (!r.IsActive && await _db.WarehouseLocations.AnyAsync(x => x.ZoneId == id && x.IsActive, ct))
            throw new InvalidOperationException("Hãy ngừng hoạt động các vị trí thuộc khu vực trước.");
        e.Description = Clean(r.Description); e.IsActive = r.IsActive;
        await _db.SaveChangesAsync(ct); return await GetZoneDtoAsync(id, ct);
    }

    public async Task<bool> DeleteWarehouseZoneAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.WarehouseZones.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        if (await _db.WarehouseLocations.AnyAsync(x => x.ZoneId == id, ct))
            throw new InvalidOperationException("Khu vực còn vị trí lưu trữ. Hãy xóa hoặc chuyển vị trí trước.");
        _db.WarehouseZones.Remove(e); await _db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<WarehouseLocationDto>> GetWarehouseLocationsAsync(Guid? zoneId, CancellationToken ct)
    {
        var q = _db.WarehouseLocations.AsNoTracking().Include(x => x.Zone).ThenInclude(x => x.Warehouse).AsQueryable();
        if (zoneId.HasValue) q = q.Where(x => x.ZoneId == zoneId.Value);
        return await q.OrderBy(x => x.Zone.Warehouse.WarehouseCode).ThenBy(x => x.Zone.ZoneCode)
            .ThenBy(x => x.LocationCode).Select(x => new WarehouseLocationDto(x.Id, x.ZoneId,
                x.Zone.Warehouse.WarehouseCode, x.Zone.ZoneCode, x.LocationCode, x.Description,
                x.MaxWeight, x.MaxVolume, x.IsActive)).ToListAsync(ct);
    }

    public async Task<WarehouseLocationDto> CreateWarehouseLocationAsync(CreateWarehouseLocationRequest r, CancellationToken ct)
    {
        ValidateCode(r.LocationCode);
        ValidateCapacity(r.MaxWeight, r.MaxVolume);
        if (!await _db.WarehouseZones.AnyAsync(x => x.Id == r.ZoneId && x.IsActive && x.Warehouse.IsActive, ct))
            throw new InvalidOperationException("Khu vực hoặc kho không tồn tại/đã ngừng hoạt động.");
        var code = r.LocationCode.Trim();
        if (await _db.WarehouseLocations.AnyAsync(x => x.ZoneId == r.ZoneId && x.LocationCode == code, ct))
            throw new InvalidOperationException("Mã vị trí đã tồn tại trong khu vực.");
        var e = new WarehouseLocation { ZoneId = r.ZoneId, LocationCode = code,
            Description = Clean(r.Description), MaxWeight = r.MaxWeight, MaxVolume = r.MaxVolume };
        _db.WarehouseLocations.Add(e); await _db.SaveChangesAsync(ct);
        return await GetLocationDtoAsync(e.Id, ct);
    }

    public async Task<WarehouseLocationDto?> UpdateWarehouseLocationAsync(Guid id, UpdateWarehouseLocationRequest r, CancellationToken ct)
    {
        ValidateCode(r.LocationCode);
        ValidateCapacity(r.MaxWeight, r.MaxVolume);
        var e = await _db.WarehouseLocations.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return null;
        if (r.IsActive && !await _db.WarehouseZones.AnyAsync(x => x.Id == r.ZoneId && x.IsActive && x.Warehouse.IsActive, ct))
            throw new InvalidOperationException("Không thể kích hoạt vị trí thuộc khu vực hoặc kho đã ngừng hoạt động.");
        var code = r.LocationCode.Trim();
        if (await _db.WarehouseLocations.AnyAsync(x => x.Id != id && x.ZoneId == r.ZoneId && x.LocationCode == code, ct))
            throw new InvalidOperationException("Mã vị trí đã tồn tại trong khu vực.");
        var balances = await (from balance in _db.InventoryBalances.AsNoTracking()
                              join cargo in _db.Cargoes.AsNoTracking() on balance.CargoId equals cargo.Id
                              where balance.LocationId == id
                              select new
                              {
                                  balance.QuantityOnHand,
                                  balance.QuantityReserved,
                                  Weight = cargo.Quantity > 0 ? (cargo.GrossWeight ?? 0m) / cargo.Quantity * balance.QuantityOnHand : 0m,
                                  Volume = cargo.Quantity > 0 ? (cargo.Volume ?? 0m) / cargo.Quantity * balance.QuantityOnHand : 0m
                              }).ToListAsync(ct);
        var occupiedWeight = balances.Sum(x => x.Weight);
        var occupiedVolume = balances.Sum(x => x.Volume);
        if (r.MaxWeight.HasValue && occupiedWeight > r.MaxWeight.Value)
            throw new InvalidOperationException("Không thể giảm tải trọng tối đa thấp hơn trọng lượng hàng đang lưu.");
        if (r.MaxVolume.HasValue && occupiedVolume > r.MaxVolume.Value)
            throw new InvalidOperationException("Không thể giảm thể tích tối đa thấp hơn thể tích hàng đang lưu.");
        var hasOperationalHistory = await _db.InventoryMovements.AnyAsync(x => x.FromLocationId == id || x.ToLocationId == id, ct)
            || await _db.InventoryCounts.AnyAsync(x => x.LocationId == id || _db.InventoryCountDetails.Any(d => d.InventoryCountId == x.Id && d.LocationId == id), ct)
            || await _db.PickingTasks.AnyAsync(x => x.LocationId == id, ct);
        if ((hasOperationalHistory || balances.Any(x => x.QuantityOnHand > 0)) && e.ZoneId != r.ZoneId)
            throw new InvalidOperationException("Không thể chuyển vị trí sang khu vực khác sau khi đã phát sinh nghiệp vụ hoặc còn hàng tồn; hãy tạo vị trí mới.");
        if (!r.IsActive && (balances.Any(x => x.QuantityOnHand > 0 || x.QuantityReserved > 0) ||
            await _db.PickingTasks.AnyAsync(x => x.LocationId == id && x.Status != "Completed", ct) ||
            await (from detail in _db.InventoryCountDetails
                   join count in _db.InventoryCounts on detail.InventoryCountId equals count.Id
                   where detail.LocationId == id && count.Status == "Pending"
                   select detail.Id).AnyAsync(ct)))
            throw new InvalidOperationException("Không thể ngừng vị trí đang chứa hàng, còn nhiệm vụ lấy hàng hoặc đang được kiểm kê.");
        e.ZoneId = r.ZoneId; e.LocationCode = code; e.Description = Clean(r.Description);
        e.MaxWeight = r.MaxWeight; e.MaxVolume = r.MaxVolume; e.IsActive = r.IsActive;
        await _db.SaveChangesAsync(ct); return await GetLocationDtoAsync(id, ct);
    }

    public async Task<bool> DeleteWarehouseLocationAsync(Guid id, CancellationToken ct)
    {
        var e = await _db.WarehouseLocations.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return false;
        if (await _db.InventoryBalances.AnyAsync(x => x.LocationId == id, ct) ||
            await _db.InventoryMovements.AnyAsync(x => x.FromLocationId == id || x.ToLocationId == id, ct) ||
            await _db.InventoryCounts.AnyAsync(x => x.LocationId == id, ct) ||
            await _db.PickingTasks.AnyAsync(x => x.LocationId == id, ct))
            throw new InvalidOperationException("Vị trí đã phát sinh nghiệp vụ. Hãy ngừng hoạt động thay vì xóa.");
        _db.WarehouseLocations.Remove(e); await _db.SaveChangesAsync(ct); return true;
    }

    private async Task<WarehouseZoneDto> GetZoneDtoAsync(Guid id, CancellationToken ct) =>
        await _db.WarehouseZones.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new WarehouseZoneDto(x.Id, x.WarehouseId, x.Warehouse.WarehouseCode,
                x.ZoneCode, x.ZoneName, x.Description, x.IsActive)).SingleAsync(ct);

    private async Task<WarehouseLocationDto> GetLocationDtoAsync(Guid id, CancellationToken ct) =>
        await _db.WarehouseLocations.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new WarehouseLocationDto(x.Id, x.ZoneId, x.Zone.Warehouse.WarehouseCode,
                x.Zone.ZoneCode, x.LocationCode, x.Description, x.MaxWeight, x.MaxVolume, x.IsActive)).SingleAsync(ct);

    private static CustomerDto ToDto(Customer x) =>
        new(x.Id, x.CustomerCode, x.CompanyName, x.TaxCode, x.ContactPerson, x.Email, x.PhoneNumber, x.Address, x.IsActive);

    private static WarehouseDto ToDto(Warehouse x) =>
        new(x.Id, x.WarehouseCode, x.WarehouseName, x.Address, x.Description, x.TotalArea, x.IsActive);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static void ValidateCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > 50)
            throw new InvalidOperationException("Mã không được để trống và tối đa 50 ký tự.");
    }
    private static void ValidateCodeAndName(string? code, string? name)
    {
        ValidateCode(code);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
            throw new InvalidOperationException("Tên không được để trống và tối đa 200 ký tự.");
    }
    private static void ValidateCapacity(decimal? weight, decimal? volume)
    {
        if (weight < 0 || volume < 0)
            throw new InvalidOperationException("Sức chứa không được âm.");
    }
}
