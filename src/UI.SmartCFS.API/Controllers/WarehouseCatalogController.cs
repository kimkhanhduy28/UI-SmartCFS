using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Infrastructure.Persistence;
namespace UI.SmartCFS.API.Controllers;
[ApiController]
[Route("api/warehouse-catalog")]
public sealed class WarehouseCatalogController(AppDbContext db) : ControllerBase
{
 [HttpGet("cargoes")]
 public async Task<IActionResult> Cargoes(CancellationToken ct)=>Ok(await db.Cargoes.AsNoTracking().OrderBy(x=>x.CargoCode).Select(x=>new{x.Id,x.CargoCode,x.CargoName,x.Unit}).ToListAsync(ct));
 [HttpGet("locations")]
 public async Task<IActionResult> Locations(CancellationToken ct)=>Ok(await(from l in db.WarehouseLocations.AsNoTracking() join z in db.WarehouseZones.AsNoTracking() on l.ZoneId equals z.Id join w in db.Warehouses.AsNoTracking() on z.WarehouseId equals w.Id where l.IsActive&&z.IsActive&&w.IsActive orderby w.WarehouseCode,z.ZoneCode,l.LocationCode select new{l.Id,l.LocationCode,z.ZoneName,w.WarehouseName}).ToListAsync(ct));
 [HttpGet("warehouses")]
 public async Task<IActionResult> Warehouses(CancellationToken ct)=>Ok(await db.Warehouses.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.WarehouseCode).Select(x=>new{x.Id,x.WarehouseCode,x.WarehouseName,x.Address,x.TotalArea}).ToListAsync(ct));
 [HttpGet("zones")]
 public async Task<IActionResult> Zones(CancellationToken ct)=>Ok(await db.WarehouseZones.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.ZoneCode).Select(x=>new{x.Id,x.WarehouseId,x.ZoneCode,x.ZoneName}).ToListAsync(ct));
 [HttpGet("customers")]
 public async Task<IActionResult> Customers(CancellationToken ct)=>Ok(await db.Customers.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.CustomerCode).Select(x=>new{x.Id,x.CustomerCode,x.CompanyName}).ToListAsync(ct));
 [HttpGet("shipments")]
 public async Task<IActionResult> Shipments(CancellationToken ct)=>Ok(await db.Shipments.AsNoTracking().OrderByDescending(x=>x.CreatedAt).Select(x=>new{x.Id,x.ShipmentCode,x.CustomerId,x.Status}).ToListAsync(ct));
}
