using System.Security.Claims;
using UI.SmartCFS.Domain.Entities.Audit;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.API.Middleware;

public sealed class AuditLogMiddleware
{
    private readonly RequestDelegate _next;
    public AuditLogMiddleware(RequestDelegate next)=>_next=next;

    public async Task InvokeAsync(HttpContext context,IServiceScopeFactory scopeFactory)
    {
        var method=context.Request.Method;
        var shouldLog=HttpMethods.IsPost(method)||HttpMethods.IsPut(method)||HttpMethods.IsPatch(method)||HttpMethods.IsDelete(method);
        if(!shouldLog||context.Request.Path.StartsWithSegments("/swagger")){await _next(context);return;}
        try{await _next(context);}
        finally
        {
            try
            {
                await using var scope=scopeFactory.CreateAsyncScope();
                var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Guid? userId=Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:null;
                var segments=context.Request.Path.Value?.Split('/',StringSplitOptions.RemoveEmptyEntries)??[];
                var entityName=segments.Length>2?segments[2]:"Unknown";
                var entityId=segments.FirstOrDefault(x=>Guid.TryParse(x,out _));
                db.AuditLogs.Add(new AuditLog
                {
                    UserId=userId,Action=$"{method} {context.Request.Path.Value} [{context.Response.StatusCode}]",
                    EntityName=entityName.Length>100?entityName[..100]:entityName,
                    EntityId=entityId,IpAddress=context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent=context.Request.Headers["User-Agent"].ToString() is {Length:>0} ua?ua[..Math.Min(ua.Length,500)]:null,
                    CreatedAt=DateTime.UtcNow
                });
                await db.SaveChangesAsync(CancellationToken.None);
            }
            catch
            {
                // Audit failures must not replace the original API response.
            }
        }
    }
}
