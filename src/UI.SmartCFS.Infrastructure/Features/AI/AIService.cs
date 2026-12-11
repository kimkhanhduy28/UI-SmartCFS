using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.AI.DTOs;
using UI.SmartCFS.Application.Features.AI.Interfaces;
using UI.SmartCFS.Domain.Entities.AI;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.AI;

public sealed class AIService : IAIService
{
    private readonly AppDbContext _db;
    public AIService(AppDbContext db)=>_db=db;
    public async Task<IReadOnlyList<AIRequestDto>> GetRequestsAsync(string? status,CancellationToken ct)
    {
        var q=_db.AIRequests.AsNoTracking().AsQueryable();if(!string.IsNullOrWhiteSpace(status))q=q.Where(x=>x.Status==status);
        return await q.OrderByDescending(x=>x.RequestedAt).Select(x=>new AIRequestDto(x.Id,x.RequestCode,x.ModelName,x.TaskType,x.InputData,x.Status,x.RequestedBy,x.RequestedAt,x.StartedAt,x.CompletedAt,x.ErrorMessage)).ToListAsync(ct);
    }
    public async Task<AIRequestDto> CreateRequestAsync(CreateAIRequest r,Guid? userId,CancellationToken ct)
    {
        Code(r.RequestCode);if(string.IsNullOrWhiteSpace(r.ModelName)||string.IsNullOrWhiteSpace(r.TaskType))throw new InvalidOperationException("Model và loại tác vụ là bắt buộc.");
        if(await _db.AIRequests.AnyAsync(x=>x.RequestCode==r.RequestCode.Trim(),ct))throw new InvalidOperationException("Mã yêu cầu AI đã tồn tại.");
        var e=new AIRequest{RequestCode=r.RequestCode.Trim(),ModelName=r.ModelName.Trim(),TaskType=r.TaskType.Trim(),InputData=Clean(r.InputData),RequestedBy=userId,Status="Pending"};
        _db.AIRequests.Add(e);await _db.SaveChangesAsync(ct);return ToDto(e);
    }
    public async Task<AIResultDto> CompleteRequestAsync(Guid id,CompleteAIRequest r,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(r.ResultType)||r.ConfidenceScore is <0 or >1)throw new InvalidOperationException("Loại kết quả hoặc độ tin cậy không hợp lệ (0 đến 1).");
        var e=await _db.AIRequests.FirstOrDefaultAsync(x=>x.Id==id,ct)??throw new InvalidOperationException("Yêu cầu AI không tồn tại.");
        if(e.Status is "Completed" or "Failed")throw new InvalidOperationException("Yêu cầu AI đã kết thúc.");
        e.Status="Completed";e.StartedAt??=DateTime.UtcNow;e.CompletedAt=DateTime.UtcNow;
        var result=new AIResult{AIRequestId=id,ResultType=r.ResultType.Trim(),OutputData=Clean(r.OutputData),ConfidenceScore=r.ConfidenceScore,Explanation=Clean(r.Explanation)};
        _db.AIResults.Add(result);await _db.SaveChangesAsync(ct);
        return new(result.Id,result.AIRequestId,result.ResultType,result.OutputData,result.ConfidenceScore,result.Explanation,result.Status,result.GeneratedAt);
    }
    public async Task<IReadOnlyList<AIAlertDto>> GetAlertsAsync(string? status,string? severity,CancellationToken ct)
    {
        var q=_db.AIAlerts.AsNoTracking().AsQueryable();if(!string.IsNullOrWhiteSpace(status))q=q.Where(x=>x.Status==status);if(!string.IsNullOrWhiteSpace(severity))q=q.Where(x=>x.Severity==severity);
        return await q.OrderByDescending(x=>x.CreatedAt).Select(x=>ToDto(x)).ToListAsync(ct);
    }
    public async Task<AIAlertDto> CreateAlertAsync(CreateAIAlertRequest r,CancellationToken ct)
    {
        Code(r.AlertCode);if(string.IsNullOrWhiteSpace(r.AlertType)||string.IsNullOrWhiteSpace(r.Title)||string.IsNullOrWhiteSpace(r.Description))throw new InvalidOperationException("Loại, tiêu đề và mô tả cảnh báo là bắt buộc.");
        if(r.Severity is not ("Low" or "Medium" or "High" or "Critical"))throw new InvalidOperationException("Mức độ cảnh báo không hợp lệ.");
        if(await _db.AIAlerts.AnyAsync(x=>x.AlertCode==r.AlertCode.Trim(),ct))throw new InvalidOperationException("Mã cảnh báo đã tồn tại.");
        if(r.AIRequestId.HasValue&&!await _db.AIRequests.AnyAsync(x=>x.Id==r.AIRequestId,ct))throw new InvalidOperationException("Yêu cầu AI không tồn tại.");
        var e=new AIAlert{AlertCode=r.AlertCode.Trim(),AIRequestId=r.AIRequestId,AlertType=r.AlertType.Trim(),Title=r.Title.Trim(),Description=r.Description.Trim(),Severity=r.Severity,RelatedCargoId=r.RelatedCargoId,RelatedWarehouseId=r.RelatedWarehouseId,AssignedTo=r.AssignedTo};
        _db.AIAlerts.Add(e);await _db.SaveChangesAsync(ct);return ToDto(e);
    }
    public async Task<AIAlertDto?> ResolveAlertAsync(Guid id,string resolutionNotes,Guid? userId,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(resolutionNotes))throw new InvalidOperationException("Cần ghi chú cách xử lý cảnh báo.");
        var e=await _db.AIAlerts.FirstOrDefaultAsync(x=>x.Id==id,ct);if(e is null)return null;
        if(e.Status=="Resolved")throw new InvalidOperationException("Cảnh báo đã được xử lý.");
        e.Status="Resolved";e.ResolvedBy=userId;e.ResolvedAt=DateTime.UtcNow;e.ResolutionNotes=resolutionNotes.Trim();
        await _db.SaveChangesAsync(ct);return ToDto(e);
    }
    private static AIRequestDto ToDto(AIRequest x)=>new(x.Id,x.RequestCode,x.ModelName,x.TaskType,x.InputData,x.Status,x.RequestedBy,x.RequestedAt,x.StartedAt,x.CompletedAt,x.ErrorMessage);
    private static AIAlertDto ToDto(AIAlert x)=>new(x.Id,x.AlertCode,x.AIRequestId,x.AlertType,x.Title,x.Description,x.Severity,x.Status,x.RelatedCargoId,x.RelatedWarehouseId,x.AssignedTo,x.ResolvedBy,x.ResolvedAt,x.ResolutionNotes,x.CreatedAt);
    private static string? Clean(string? x)=>string.IsNullOrWhiteSpace(x)?null:x.Trim();
    private static void Code(string? x){if(string.IsNullOrWhiteSpace(x)||x.Trim().Length>50)throw new InvalidOperationException("Mã bắt buộc và tối đa 50 ký tự.");}
}
