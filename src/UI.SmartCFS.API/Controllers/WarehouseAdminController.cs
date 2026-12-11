using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/warehouse-admin")]
public sealed class WarehouseAdminController(AppDbContext db) : ControllerBase
{
    [HttpPost("warehouses")]
    public async Task<IActionResult> CreateWarehouse(WarehouseRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Code) || string.IsNullOrWhiteSpace(r.Name))
            return BadRequest(new { message = "Mã kho và tên kho là bắt buộc." });
        if (await db.Warehouses.AnyAsync(x => x.WarehouseCode == r.Code.Trim(), ct))
            return Conflict(new { message = "Mã kho đã tồn tại." });
        var entity = new Warehouse { WarehouseCode = r.Code.Trim(), WarehouseName = r.Name.Trim(), Address = r.Address, Description = r.Description, TotalArea = r.TotalArea };
        db.Warehouses.Add(entity); await db.SaveChangesAsync(ct);
        return Created($"/api/warehouse-catalog/warehouses", new { entity.Id, entity.WarehouseCode, entity.WarehouseName });
    }

    [HttpPost("zones")]
    public async Task<IActionResult> CreateZone(ZoneRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Code) || string.IsNullOrWhiteSpace(r.Name))
            return BadRequest(new { message = "Mã khu và tên khu là bắt buộc." });
        if (!await db.Warehouses.AnyAsync(x => x.Id == r.WarehouseId && x.IsActive, ct))
            return BadRequest(new { message = "Kho không tồn tại hoặc đã khóa." });
        if (await db.WarehouseZones.AnyAsync(x => x.WarehouseId == r.WarehouseId && x.ZoneCode == r.Code.Trim(), ct))
            return Conflict(new { message = "Mã khu đã tồn tại trong kho." });
        var entity = new WarehouseZone { WarehouseId = r.WarehouseId, ZoneCode = r.Code.Trim(), ZoneName = r.Name.Trim(), Description = r.Description };
        db.WarehouseZones.Add(entity); await db.SaveChangesAsync(ct);
        return Ok(new { entity.Id, entity.ZoneCode, entity.ZoneName });
    }

    [HttpPost("locations")]
    public async Task<IActionResult> CreateLocation(LocationRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Code)) return BadRequest(new { message = "Mã vị trí là bắt buộc." });
        if (!await db.WarehouseZones.AnyAsync(x => x.Id == r.ZoneId && x.IsActive, ct))
            return BadRequest(new { message = "Khu vực không tồn tại hoặc đã khóa." });
        if (await db.WarehouseLocations.AnyAsync(x => x.ZoneId == r.ZoneId && x.LocationCode == r.Code.Trim(), ct))
            return Conflict(new { message = "Mã vị trí đã tồn tại trong khu vực." });
        var entity = new WarehouseLocation { ZoneId = r.ZoneId, LocationCode = r.Code.Trim(), Description = r.Description, MaxWeight = r.MaxWeight, MaxVolume = r.MaxVolume };
        db.WarehouseLocations.Add(entity); await db.SaveChangesAsync(ct);
        return Ok(new { entity.Id, entity.LocationCode });
    }

    [HttpPost("customers")]
    public async Task<IActionResult> CreateCustomer(CustomerRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Code) || string.IsNullOrWhiteSpace(r.CompanyName))
            return BadRequest(new { message = "Mã khách hàng và tên công ty là bắt buộc." });
        if (await db.Customers.AnyAsync(x => x.CustomerCode == r.Code.Trim(), ct))
            return Conflict(new { message = "Mã khách hàng đã tồn tại." });
        var entity = new Customer { CustomerCode = r.Code.Trim(), CompanyName = r.CompanyName.Trim(), TaxCode = r.TaxCode, ContactPerson = r.ContactPerson, Email = r.Email, PhoneNumber = r.PhoneNumber, Address = r.Address };
        db.Customers.Add(entity); await db.SaveChangesAsync(ct);
        return Ok(new { entity.Id, entity.CustomerCode, entity.CompanyName });
    }

    [HttpPost("shipments")]
    public async Task<IActionResult> CreateShipment(ShipmentRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Code)) return BadRequest(new { message = "Mã lô hàng là bắt buộc." });
        if (!await db.Customers.AnyAsync(x => x.Id == r.CustomerId && x.IsActive, ct))
            return BadRequest(new { message = "Khách hàng không tồn tại hoặc đã khóa." });
        if (await db.Shipments.AnyAsync(x => x.ShipmentCode == r.Code.Trim(), ct))
            return Conflict(new { message = "Mã lô hàng đã tồn tại." });
        var entity = new Shipment { ShipmentCode = r.Code.Trim(), CustomerId = r.CustomerId, Description = r.Description, CargoType = "LCL", Status = "Expected", ExpectedArrival = r.ExpectedArrival };
        db.Shipments.Add(entity); await db.SaveChangesAsync(ct);
        return Ok(new { entity.Id, entity.ShipmentCode });
    }

    [HttpPost("cargoes")]
    public async Task<IActionResult> CreateCargo(CargoRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Code) || string.IsNullOrWhiteSpace(r.Name) || r.Quantity <= 0)
            return BadRequest(new { message = "Mã hàng, tên hàng và số lượng hợp lệ là bắt buộc." });
        if (!await db.Shipments.AnyAsync(x => x.Id == r.ShipmentId, ct))
            return BadRequest(new { message = "Không tìm thấy lô hàng." });
        if (await db.Cargoes.AnyAsync(x => x.CargoCode == r.Code.Trim(), ct))
            return Conflict(new { message = "Mã hàng đã tồn tại." });
        var entity = new Cargo { CargoCode = r.Code.Trim(), CargoName = r.Name.Trim(), ShipmentId = r.ShipmentId, Quantity = r.Quantity, Unit = string.IsNullOrWhiteSpace(r.Unit) ? "PCS" : r.Unit.Trim(), HSCode = r.HSCode, Description = r.Description, GrossWeight = r.GrossWeight, Volume = r.Volume };
        db.Cargoes.Add(entity); await db.SaveChangesAsync(ct);
        return Ok(new { entity.Id, entity.CargoCode, entity.CargoName });
    }

    public sealed record WarehouseRequest(string Code, string Name, string? Address, string? Description, decimal TotalArea);
    public sealed record ZoneRequest(Guid WarehouseId, string Code, string Name, string? Description);
    public sealed record LocationRequest(Guid ZoneId, string Code, string? Description, decimal? MaxWeight, decimal? MaxVolume);
    public sealed record CustomerRequest(string Code, string CompanyName, string? TaxCode, string? ContactPerson, string? Email, string? PhoneNumber, string? Address);
    public sealed record ShipmentRequest(string Code, Guid CustomerId, string? Description, DateTime? ExpectedArrival);
    public sealed record CargoRequest(string Code, string Name, Guid ShipmentId, decimal Quantity, string? Unit, string? HSCode, string? Description, decimal? GrossWeight, decimal? Volume);
}
