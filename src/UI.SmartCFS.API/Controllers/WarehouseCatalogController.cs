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
}
