using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(AppDbContext db) : ControllerBase
{
    [HttpGet("warehouse")]
    public async Task<IActionResult> GetWarehouseDashboard(CancellationToken ct)
    {
        var warehouseCount = await db.Warehouses.CountAsync(x => x.IsActive, ct);
        var cargoCount = await db.Cargoes.CountAsync(ct);
        var balanceRows = await db.InventoryBalances.AsNoTracking().ToListAsync(ct);
        var movementToday = await db.InventoryMovements.CountAsync(x => x.MovementDate >= DateTime.UtcNow.Date, ct);
        var activeHolds = await db.CargoHolds.CountAsync(x => x.Status == "Active", ct);
        var openCounts = await db.InventoryCounts.CountAsync(x => x.Status != "Completed" && x.Status != "Cancelled", ct);
        var lowStock = balanceRows.Count(x => x.QuantityOnHand - x.QuantityReserved <= 5 && x.QuantityOnHand > 0);
        var totalOnHand = balanceRows.Sum(x => x.QuantityOnHand);
        var totalReserved = balanceRows.Sum(x => x.QuantityReserved);

        var movementSummary = await db.InventoryMovements.AsNoTracking()
            .Where(x => x.MovementDate >= DateTime.UtcNow.Date)
            .GroupBy(x => x.MovementType)
            .Select(g => new { type = g.Key, quantity = g.Sum(x => x.Quantity), count = g.Count() })
            .ToListAsync(ct);

        var recentMovements = await (from movement in db.InventoryMovements.AsNoTracking()
                                     join cargo in db.Cargoes.AsNoTracking() on movement.CargoId equals cargo.Id
                                     orderby movement.MovementDate descending
                                     select new { movement.MovementType, movement.Quantity, movement.ReferenceCode,
                                         movement.MovementDate, cargo.CargoCode, cargo.CargoName })
            .Take(8).ToListAsync(ct);

        return Ok(new
        {
            warehouseCount, cargoCount, totalOnHand, totalReserved,
            totalAvailable = totalOnHand - totalReserved,
            movementToday, activeHolds, openCounts, lowStock,
            movementSummary, recentMovements
        });
    }
}
