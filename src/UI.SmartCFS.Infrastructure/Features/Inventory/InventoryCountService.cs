using System.Data;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Inventory.DTOs;
using UI.SmartCFS.Application.Features.Inventory.Interfaces;
using UI.SmartCFS.Domain.Entities.Inventory;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Inventory;

public sealed class InventoryCountService : IInventoryCountService
{
    private readonly AppDbContext _db;
    public InventoryCountService(AppDbContext db) => _db=db;

    public async Task<IReadOnlyList<InventoryCountDto>> GetCountsAsync(string? status,CancellationToken ct)
    {
        var query=_db.InventoryCounts.AsNoTracking().AsQueryable();
        if(!string.IsNullOrWhiteSpace(status))query=query.Where(x=>x.Status==status);
        var headers=await query.OrderByDescending(x=>x.CountDate)
            .Select(x=>new
            {
                x.Id,x.CountCode,x.WarehouseId,
                WarehouseName=_db.Warehouses.Where(w=>w.Id==x.WarehouseId).Select(w=>w.WarehouseName).FirstOrDefault()??"",
                x.LocationId,x.CountDate,x.Status,x.CreatedBy,x.ApprovedBy,x.Notes
            }).ToListAsync(ct);
        if(headers.Count==0)return Array.Empty<InventoryCountDto>();
        var ids=headers.Select(x=>x.Id).ToArray();
        var lines=await _db.InventoryCountDetails.AsNoTracking()
            .Where(x=>ids.Contains(x.InventoryCountId))
            .Select(x=>new
            {
                CountId=x.InventoryCountId,
                Line=new InventoryCountLineDto(x.Id,x.CargoId,
                    _db.Cargoes.Where(c=>c.Id==x.CargoId).Select(c=>c.CargoCode).FirstOrDefault()??"",
                    x.LocationId,_db.WarehouseLocations.Where(l=>l.Id==x.LocationId).Select(l=>l.LocationCode).FirstOrDefault()??"",
                    x.SystemQuantity,x.ActualQuantity,x.ActualQuantity-x.SystemQuantity,x.Notes)
            })
            .ToListAsync(ct);
        var grouped=lines.GroupBy(x=>x.CountId).ToDictionary(x=>x.Key,x=>x.Select(y=>y.Line).ToList());
        return headers.Select(h=>new InventoryCountDto(h.Id,h.CountCode,h.WarehouseId,h.WarehouseName,
            h.LocationId,h.CountDate,h.Status,h.CreatedBy,h.ApprovedBy,h.Notes,
            grouped.TryGetValue(h.Id,out var details)?details:Array.Empty<InventoryCountLineDto>()))
            .ToList();
    }
    public async Task<InventoryCountDto> CreateCountAsync(CreateInventoryCountRequest r,Guid? userId,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(r.CountCode)||r.CountCode.Trim().Length>50)throw new InvalidOperationException("Mã kiểm kê bắt buộc và tối đa 50 ký tự.");
        if(r.CountDate==default)throw new InvalidOperationException("Ngày kiểm kê không hợp lệ.");
        if(r.Lines is null||r.Lines.Count==0)throw new InvalidOperationException("Phiếu kiểm kê phải có ít nhất một dòng.");
        if(r.Lines.Any(x=>x.ActualQuantity<0))throw new InvalidOperationException("Số lượng thực tế không được âm.");
        if(r.Lines.GroupBy(x=>new{x.CargoId,x.LocationId}).Any(g=>g.Count()>1))throw new InvalidOperationException("Không được trùng hàng hóa và vị trí trong phiếu.");
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(await _db.InventoryCounts.AnyAsync(x=>x.CountCode==r.CountCode.Trim(),ct))throw new InvalidOperationException("Mã kiểm kê đã tồn tại.");
        if(!await _db.Warehouses.AnyAsync(x=>x.Id==r.WarehouseId&&x.IsActive,ct))throw new InvalidOperationException("Kho không tồn tại hoặc đã ngừng hoạt động.");
        if(r.LocationId.HasValue&&!await _db.WarehouseLocations.AnyAsync(x=>x.Id==r.LocationId&&x.IsActive&&x.Zone.WarehouseId==r.WarehouseId,ct))throw new InvalidOperationException("Vị trí không thuộc kho hoặc đã ngừng hoạt động.");
        var count=new InventoryCount{CountCode=r.CountCode.Trim(),WarehouseId=r.WarehouseId,LocationId=r.LocationId,CountDate=r.CountDate,CreatedBy=userId,Notes=Clean(r.Notes),Status="Pending"};
        var cargoIds = r.Lines.Select(x => x.CargoId).Distinct().ToArray();
        var locationIds = r.Lines.Select(x => x.LocationId).Distinct().ToArray();
        var existingCargoIds = await _db.Cargoes.AsNoTracking()
            .Where(x => cargoIds.Contains(x.Id))
            .Select(x => x.Id).ToListAsync(ct);
        if (existingCargoIds.Count != cargoIds.Length)
            throw new InvalidOperationException("Có hàng hóa không tồn tại.");

        var validLocations = await _db.WarehouseLocations.AsNoTracking()
            .Where(x => locationIds.Contains(x.Id) && x.IsActive && x.Zone.WarehouseId == r.WarehouseId)
            .Select(x => x.Id).ToListAsync(ct);
        if (validLocations.Count != locationIds.Length ||
            (r.LocationId.HasValue && locationIds.Any(x => x != r.LocationId.Value)))
            throw new InvalidOperationException("Vị trí kiểm kê không hợp lệ.");

        var pendingKeys = await (
            from detail in _db.InventoryCountDetails.AsNoTracking()
            join header in _db.InventoryCounts.AsNoTracking() on detail.InventoryCountId equals header.Id
            where cargoIds.Contains(detail.CargoId) && locationIds.Contains(detail.LocationId)
                && header.Status == "Pending"
            select new { detail.CargoId, detail.LocationId }).ToListAsync(ct);
        if (pendingKeys.Any(x => r.Lines.Any(line =>
            line.CargoId == x.CargoId && line.LocationId == x.LocationId)))
            throw new InvalidOperationException("Hàng hóa/vị trí này đang nằm trong một phiếu kiểm kê chờ duyệt.");

        var balances = await _db.InventoryBalances.AsNoTracking()
            .Where(x => cargoIds.Contains(x.CargoId) && locationIds.Contains(x.LocationId))
            .ToDictionaryAsync(x => (x.CargoId, x.LocationId), x => x.QuantityOnHand, ct);

        foreach (var line in r.Lines)
        {
            balances.TryGetValue((line.CargoId, line.LocationId), out var systemQuantity);
            _db.InventoryCountDetails.Add(new InventoryCountDetail
            {
                InventoryCountId = count.Id,
                CargoId = line.CargoId,
                LocationId = line.LocationId,
                SystemQuantity = systemQuantity,
                ActualQuantity = line.ActualQuantity,
                Notes = Clean(line.Notes)
            });
        }
        _db.InventoryCounts.Add(count);await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await DtoAsync(count.Id,ct);
    }
    public async Task<InventoryCountDto?> ApproveCountAsync(Guid id,Guid? userId,CancellationToken ct)
    {
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var count=await _db.InventoryCounts.FirstOrDefaultAsync(x=>x.Id==id,ct);
        if(count is null)return null;
        if(count.Status!="Pending")throw new InvalidOperationException("Chỉ phiếu kiểm kê đang chờ mới được duyệt.");
        var lines=await _db.InventoryCountDetails.Where(x=>x.InventoryCountId==id).ToListAsync(ct);
        if(lines.Count==0)throw new InvalidOperationException("Phiếu kiểm kê không có chi tiết để duyệt.");
        foreach(var line in lines)
        {
            var balance=await _db.InventoryBalances.FirstOrDefaultAsync(x=>x.CargoId==line.CargoId&&x.LocationId==line.LocationId,ct);
            if (balance is not null && (balance.QuantityOnHand < 0 || balance.QuantityReserved < 0 ||
                balance.QuantityReserved > balance.QuantityOnHand))
                throw new InvalidOperationException("Dữ liệu tồn kho hiện tại không hợp lệ; không thể duyệt kiểm kê.");

            var current=balance?.QuantityOnHand??0;
            var diff=line.ActualQuantity-current;
            if(balance is null&&line.ActualQuantity>0)
            {
                balance=new InventoryBalance{CargoId=line.CargoId,LocationId=line.LocationId,QuantityOnHand=line.ActualQuantity,Status="Available"};
                _db.InventoryBalances.Add(balance);
            }
            else if(balance is not null)
            {
                if(line.ActualQuantity<balance.QuantityReserved)throw new InvalidOperationException("Số lượng thực tế thấp hơn lượng đang được giữ; cần xử lý nhiệm vụ lấy hàng trước.");
                balance.QuantityOnHand=line.ActualQuantity;balance.Status=line.ActualQuantity==0?"Empty":"Available";balance.LastUpdatedAt=DateTime.UtcNow;
            }
            if(diff!=0)_db.InventoryMovements.Add(new InventoryMovement{CargoId=line.CargoId,FromLocationId=diff<0?line.LocationId:null,ToLocationId=diff>0?line.LocationId:null,MovementType="ADJUSTMENT",Quantity=Math.Abs(diff),ReferenceCode=count.CountCode,Notes=string.IsNullOrWhiteSpace(line.Notes)?"Điều chỉnh theo kiểm kê kho":$"Điều chỉnh theo kiểm kê kho: {line.Notes.Trim()}",PerformedBy=userId,MovementDate=DateTime.UtcNow});
        }
        count.Status="Approved";count.ApprovedBy=userId;
        await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await DtoAsync(id,ct);
    }
    public async Task<InventoryCountDto?> CancelCountAsync(Guid id,Guid? userId,CancellationToken ct)
    {
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var count=await _db.InventoryCounts.FirstOrDefaultAsync(x=>x.Id==id,ct);
        if(count is null)return null;
        if(count.Status!="Pending")throw new InvalidOperationException("Chỉ phiếu kiểm kê đang chờ mới được hủy.");
        count.Status="Cancelled";
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await DtoAsync(id,ct);
    }

    private async Task<InventoryCountDto> DtoAsync(Guid id,CancellationToken ct)
    {
        var h=await _db.InventoryCounts.Where(x=>x.Id==id).Select(x=>new{x.Id,x.CountCode,x.WarehouseId,WarehouseName=_db.Warehouses.Where(w=>w.Id==x.WarehouseId).Select(w=>w.WarehouseName).FirstOrDefault()??"",x.LocationId,x.CountDate,x.Status,x.CreatedBy,x.ApprovedBy,x.Notes}).SingleAsync(ct);
        var lines=await _db.InventoryCountDetails.Where(x=>x.InventoryCountId==id).Select(x=>new InventoryCountLineDto(x.Id,x.CargoId,_db.Cargoes.Where(c=>c.Id==x.CargoId).Select(c=>c.CargoCode).FirstOrDefault()??"",x.LocationId,_db.WarehouseLocations.Where(l=>l.Id==x.LocationId).Select(l=>l.LocationCode).FirstOrDefault()??"",x.SystemQuantity,x.ActualQuantity,x.ActualQuantity-x.SystemQuantity,x.Notes)).ToListAsync(ct);
        return new(h.Id,h.CountCode,h.WarehouseId,h.WarehouseName,h.LocationId,h.CountDate,h.Status,h.CreatedBy,h.ApprovedBy,h.Notes,lines);
    }
    private static string? Clean(string? x)=>string.IsNullOrWhiteSpace(x)?null:x.Trim();
}
