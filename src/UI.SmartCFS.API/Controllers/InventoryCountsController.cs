using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/inventory-counts")]
public sealed class InventoryCountsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await db.InventoryCounts.AsNoTracking().OrderByDescending(x => x.CountDate).ToListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create(CreateCountRequest r, CancellationToken ct)
    {
        if (!await db.Warehouses.AnyAsync(x => x.Id == r.WarehouseId && x.IsActive, ct))
            return BadRequest(new { message = "Kho không tồn tại hoặc đã khóa." });
        if (r.LocationId.HasValue && !await (from location in db.WarehouseLocations
            join zone in db.WarehouseZones on location.ZoneId equals zone.Id
            where location.Id == r.LocationId && location.IsActive && zone.WarehouseId == r.WarehouseId
            select location.Id).AnyAsync(ct))
            return BadRequest(new { message = "Vị trí kiểm kê không thuộc kho đã chọn hoặc không hoạt động." });
        var count = new InventoryCount
        {
            CountCode = $"CNT-{DateTime.UtcNow:yyyyMMddHHmmss}",
            WarehouseId = r.WarehouseId, LocationId = r.LocationId,
            CountDate = DateTime.UtcNow, Status = "InProgress", Notes = r.Notes
        };
        db.InventoryCounts.Add(count); await db.SaveChangesAsync(ct);
        return Ok(count);
    }

    [HttpPost("{id:guid}/details")]
    public async Task<IActionResult> AddDetail(Guid id, CountDetailRequest r, CancellationToken ct)
    {
        var count = await db.InventoryCounts.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (count is null) return NotFound(new { message = "Không tìm thấy phiếu kiểm kê." });
        if (count.Status != "InProgress") return Conflict(new { message = "Phiếu kiểm kê không còn ở trạng thái thực hiện." });
        if (r.ActualQuantity < 0) return BadRequest(new { message = "Số lượng thực tế không được âm." });
        var validLocation = await (from location in db.WarehouseLocations
            join zone in db.WarehouseZones on location.ZoneId equals zone.Id
            where location.Id == r.LocationId && location.IsActive && zone.WarehouseId == count.WarehouseId
                && (!count.LocationId.HasValue || count.LocationId.Value == location.Id)
            select location.Id).AnyAsync(ct);
        if (!validLocation) return BadRequest(new { message = "Vị trí không thuộc phạm vi phiếu kiểm kê." });
        var balance = await db.InventoryBalances.SingleOrDefaultAsync(x => x.CargoId == r.CargoId && x.LocationId == r.LocationId, ct);
        if (balance is null) return BadRequest(new { message = "Không có tồn hệ thống cho mã hàng tại vị trí này." });
        var detail = await db.InventoryCountDetails.SingleOrDefaultAsync(x => x.InventoryCountId == id && x.CargoId == r.CargoId && x.LocationId == r.LocationId, ct);
        if (detail is null)
        {
            detail = new InventoryCountDetail { InventoryCountId = id, CargoId = r.CargoId, LocationId = r.LocationId, SystemQuantity = balance.QuantityOnHand, ActualQuantity = r.ActualQuantity, Notes = r.Notes };
            db.InventoryCountDetails.Add(detail);
        }
        else { detail.ActualQuantity = r.ActualQuantity; detail.Notes = r.Notes; }
        await db.SaveChangesAsync(ct);
        return Ok(new { detail.Id, detail.SystemQuantity, detail.ActualQuantity, detail.Difference });
    }

    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken ct)
    {
        var count = await db.InventoryCounts.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (count is null) return NotFound(new { message = "Không tìm thấy phiếu kiểm kê." });
        if (count.Status != "InProgress") return Conflict(new { message = "Phiếu kiểm kê không ở trạng thái thực hiện." });
        var details = await db.InventoryCountDetails.Where(x => x.InventoryCountId == id).ToListAsync(ct);
        if (details.Count == 0) return BadRequest(new { message = "Phiếu chưa có dòng kiểm kê." });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var detail in details)
        {
            var balance = await db.InventoryBalances.SingleAsync(x => x.CargoId == detail.CargoId && x.LocationId == detail.LocationId, ct);
            var difference = detail.ActualQuantity - balance.QuantityOnHand;
            if (difference < 0 && balance.QuantityOnHand - balance.QuantityReserved < -difference)
                return Conflict(new { message = "Số lượng thực tế thấp hơn lượng đã giữ chỗ, không thể chốt kiểm kê." });
            if (difference != 0)
            {
                balance.QuantityOnHand = detail.ActualQuantity;
                balance.LastUpdatedAt = DateTime.UtcNow;
                db.InventoryMovements.Add(new InventoryMovement
                {
                    CargoId = detail.CargoId, FromLocationId = detail.LocationId, ToLocationId = difference > 0 ? detail.LocationId : null,
                    MovementType = "COUNT_ADJUSTMENT", Quantity = Math.Abs(difference),
                    ReferenceCode = count.CountCode, Notes = "Điều chỉnh theo kết quả kiểm kê.", MovementDate = DateTime.UtcNow
                });
            }
        }
        count.Status = "Completed";
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Ok(new { message = "Đã hoàn tất kiểm kê và cập nhật tồn kho.", count.CountCode, Lines = details.Count });
    }

    public sealed record CreateCountRequest(Guid WarehouseId, Guid? LocationId, string? Notes);
    public sealed record CountDetailRequest(Guid CargoId, Guid LocationId, decimal ActualQuantity, string? Notes);
}
