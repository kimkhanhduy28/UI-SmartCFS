using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/audit")]
[Authorize(Roles = "ADMIN")]
public sealed class AuditController : ControllerBase
{
    private readonly AppDbContext _db;
    public AuditController(AppDbContext db)=>_db=db;

    [HttpGet("logs")]
    public async Task<IActionResult> GetLogs([FromQuery]int page=1,[FromQuery]int pageSize=50,
        [FromQuery]string? action=null,[FromQuery]string? entityName=null,[FromQuery]Guid? userId=null,
        CancellationToken ct=default)
    {
        page=Math.Max(1,page);pageSize=Math.Clamp(pageSize,1,200);
        var q=_db.AuditLogs.AsNoTracking().AsQueryable();
        if(!string.IsNullOrWhiteSpace(action))q=q.Where(x=>x.Action.Contains(action));
        if(!string.IsNullOrWhiteSpace(entityName))q=q.Where(x=>x.EntityName==entityName);
        if(userId.HasValue)q=q.Where(x=>x.UserId==userId);
        var total=await q.CountAsync(ct);
        var items=await q.OrderByDescending(x=>x.CreatedAt).Skip((page-1)*pageSize).Take(pageSize)
            .Select(x=>new{x.Id,x.UserId,x.Action,x.EntityName,x.EntityId,x.IpAddress,x.UserAgent,x.CreatedAt}).ToListAsync(ct);
        return Ok(new{page,pageSize,total,items});
    }
}
