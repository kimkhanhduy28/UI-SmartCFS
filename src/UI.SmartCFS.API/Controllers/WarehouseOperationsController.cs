using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/warehouse-operations")]
public sealed class WarehouseOperationsController(AppDbContext db) : ControllerBase
{
    [HttpGet("balances")]
    public async Task<IActionResult> GetBalances(CancellationToken ct)
    {
        var rows = await (from balance in db.InventoryBalances.AsNoTracking()
                          join cargo in db.Cargoes.AsNoTracking() on balance.CargoId equals cargo.Id
                          join location in db.WarehouseLocations.AsNoTracking() on balance.LocationId equals location.Id
                          select new
                          {
                              balance.Id, balance.CargoId, cargo.CargoCode, cargo.CargoName,
                              cargo.Unit, balance.LocationId, location.LocationCode,
                              balance.QuantityOnHand, balance.QuantityReserved,
                              QuantityAvailable = balance.QuantityOnHand - balance.QuantityReserved,
                              balance.Status, balance.LastUpdatedAt
                          }).OrderBy(x => x.CargoCode).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("movements")]
    public async Task<IActionResult> GetMovements([FromQuery] int take = 100, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 500);
        var rows = await (from movement in db.InventoryMovements.AsNoTracking()
                          join cargo in db.Cargoes.AsNoTracking() on movement.CargoId equals cargo.Id
                          join fromLocation in db.WarehouseLocations.AsNoTracking()
                              on movement.FromLocationId equals fromLocation.Id into fromGroup
                          from fromLocation in fromGroup.DefaultIfEmpty()
                          join toLocation in db.WarehouseLocations.AsNoTracking()
                              on movement.ToLocationId equals toLocation.Id into toGroup
                          from toLocation in toGroup.DefaultIfEmpty()
                          orderby movement.MovementDate descending
                          select new
                          {
                              movement.Id, movement.MovementType, movement.Quantity,
                              movement.ReferenceCode, movement.Notes, movement.MovementDate,
                              cargo.CargoCode, cargo.CargoName,
                              FromLocation = fromLocation == null ? null : fromLocation.LocationCode,
                              ToLocation = toLocation == null ? null : toLocation.LocationCode
                          }).Take(take).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("receive")]
    public async Task<IActionResult> Receive(ReceiveStockRequest request, CancellationToken ct)
    {
        if (request.Quantity <= 0) return BadRequest(new { message = "Số lượng nhập phải lớn hơn 0." });
        var cargo = await db.Cargoes.SingleOrDefaultAsync(x => x.Id == request.CargoId, ct);
        if (cargo is null) return NotFound(new { message = "Không tìm thấy mã hàng." });
        var location = await db.WarehouseLocations.SingleOrDefaultAsync(x => x.Id == request.LocationId && x.IsActive, ct);
        if (location is null) return BadRequest(new { message = "Vị trí kho không tồn tại hoặc đã khóa." });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var balance = await db.InventoryBalances.SingleOrDefaultAsync(
            x => x.CargoId == request.CargoId && x.LocationId == request.LocationId, ct);
        if (balance is null)
        {
            balance = new InventoryBalance
            {
                CargoId = request.CargoId, LocationId = request.LocationId,
                QuantityOnHand = 0, QuantityReserved = 0, Status = "Available"
            };
            db.InventoryBalances.Add(balance);
        }

        balance.QuantityOnHand += request.Quantity;
        balance.LastUpdatedAt = DateTime.UtcNow;
        db.InventoryMovements.Add(new InventoryMovement
        {
            CargoId = request.CargoId, ToLocationId = request.LocationId,
            MovementType = "INBOUND", Quantity = request.Quantity,
            ReferenceCode = string.IsNullOrWhiteSpace(request.ReferenceCode) ? $"RCV-{DateTime.UtcNow:yyyyMMddHHmmss}" : request.ReferenceCode.Trim(),
            Notes = request.Notes, MovementDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { message = "Đã ghi nhận nhập kho.", balance.Id, balance.QuantityOnHand });
    }

    [HttpPost("transfer")]
    public async Task<IActionResult> Transfer(TransferStockRequest request, CancellationToken ct)
    {
        if (request.Quantity <= 0) return BadRequest(new { message = "Số lượng điều chuyển phải lớn hơn 0." });
        if (request.FromLocationId == request.ToLocationId) return BadRequest(new { message = "Vị trí nguồn và đích phải khác nhau." });
        var destination = await db.WarehouseLocations.AnyAsync(x => x.Id == request.ToLocationId && x.IsActive, ct);
        if (!destination) return BadRequest(new { message = "Vị trí đích không tồn tại hoặc đã khóa." });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var source = await db.InventoryBalances.SingleOrDefaultAsync(
            x => x.CargoId == request.CargoId && x.LocationId == request.FromLocationId, ct);
        if (source is null || source.QuantityOnHand - source.QuantityReserved < request.Quantity)
            return Conflict(new { message = "Tồn khả dụng không đủ để điều chuyển." });

        var target = await db.InventoryBalances.SingleOrDefaultAsync(
            x => x.CargoId == request.CargoId && x.LocationId == request.ToLocationId, ct);
        if (target is null)
        {
            target = new InventoryBalance { CargoId = request.CargoId, LocationId = request.ToLocationId, Status = "Available" };
            db.InventoryBalances.Add(target);
        }

        source.QuantityOnHand -= request.Quantity;
        source.LastUpdatedAt = DateTime.UtcNow;
        target.QuantityOnHand += request.Quantity;
        target.LastUpdatedAt = DateTime.UtcNow;
        db.InventoryMovements.Add(new InventoryMovement
        {
            CargoId = request.CargoId, FromLocationId = request.FromLocationId, ToLocationId = request.ToLocationId,
            MovementType = "TRANSFER", Quantity = request.Quantity,
            ReferenceCode = string.IsNullOrWhiteSpace(request.ReferenceCode) ? $"TRF-{DateTime.UtcNow:yyyyMMddHHmmss}" : request.ReferenceCode.Trim(),
            Notes = request.Notes, MovementDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { message = "Điều chuyển kho thành công.", source.QuantityOnHand, target.QuantityOnHand });
    }

    [HttpPost("issue")]
    public async Task<IActionResult> Issue(IssueStockRequest request, CancellationToken ct)
    {
        if (request.Quantity <= 0) return BadRequest(new { message = "Số lượng xuất phải lớn hơn 0." });
        var balance = await db.InventoryBalances.SingleOrDefaultAsync(
            x => x.CargoId == request.CargoId && x.LocationId == request.LocationId, ct);
        if (balance is null || balance.QuantityOnHand - balance.QuantityReserved < request.Quantity)
            return Conflict(new { message = "Tồn khả dụng không đủ để xuất kho." });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        balance.QuantityOnHand -= request.Quantity;
        balance.LastUpdatedAt = DateTime.UtcNow;
        db.InventoryMovements.Add(new InventoryMovement
        {
            CargoId = request.CargoId, FromLocationId = request.LocationId,
            MovementType = "OUTBOUND", Quantity = request.Quantity,
            ReferenceCode = string.IsNullOrWhiteSpace(request.ReferenceCode) ? $"ISS-{DateTime.UtcNow:yyyyMMddHHmmss}" : request.ReferenceCode.Trim(),
            Notes = request.Notes, MovementDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { message = "Đã ghi nhận xuất kho.", balance.QuantityOnHand });
    }

    [HttpGet("smart-alerts")]
    public async Task<IActionResult> GetSmartAlerts(CancellationToken ct)
    {
        var lowStock = await (from balance in db.InventoryBalances.AsNoTracking()
                              join cargo in db.Cargoes.AsNoTracking() on balance.CargoId equals cargo.Id
                              join location in db.WarehouseLocations.AsNoTracking() on balance.LocationId equals location.Id
                              let available = balance.QuantityOnHand - balance.QuantityReserved
                              where available <= 5 && balance.QuantityOnHand > 0
                              select new { Type = "LOW_STOCK", Severity = available <= 1 ? "HIGH" : "MEDIUM",
                                  cargo.CargoCode, cargo.CargoName, location.LocationCode, Available = available,
                                  Message = "Tồn khả dụng thấp, cần kiểm tra kế hoạch nhập bổ sung." }).ToListAsync(ct);

        var activeHolds = await (from hold in db.CargoHolds.AsNoTracking()
                                 join cargo in db.Cargoes.AsNoTracking() on hold.CargoId equals cargo.Id
                                 where hold.Status == "Active"
                                 select new { Type = "CARGO_HOLD", Severity = "HIGH", cargo.CargoCode,
                                     cargo.CargoName, LocationCode = (string?)null, Available = (decimal?)null,
                                     Message = "Lô hàng đang bị giữ: " + hold.HoldReason }).ToListAsync(ct);
        return Ok(lowStock.Cast<object>().Concat(activeHolds).ToList());
    }

    public sealed record ReceiveStockRequest(Guid CargoId, Guid LocationId, decimal Quantity, string? ReferenceCode, string? Notes);
    public sealed record TransferStockRequest(Guid CargoId, Guid FromLocationId, Guid ToLocationId, decimal Quantity, string? ReferenceCode, string? Notes);
    public sealed record IssueStockRequest(Guid CargoId, Guid LocationId, decimal Quantity, string? ReferenceCode, string? Notes);
}
