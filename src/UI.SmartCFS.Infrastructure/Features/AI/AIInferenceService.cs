using System.Data;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.AI.Interfaces;
using UI.SmartCFS.Domain.Entities.AI;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.AI;

public sealed class AIInferenceService : IAIInferenceService
{
    private readonly AppDbContext _db;
    private readonly IOllamaInferenceProvider _provider;

    public AIInferenceService(AppDbContext db, IOllamaInferenceProvider provider)
    {
        _db = db;
        _provider = provider;
    }

    public async Task ExecuteAsync(Guid requestId, CancellationToken cancellationToken)
    {
        AIRequest request;
        await using (var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken))
        {
            request = await _db.AIRequests.FirstOrDefaultAsync(x => x.Id == requestId, cancellationToken)
                ?? throw new KeyNotFoundException("Không tìm thấy yêu cầu AI.");

            if (request.Status is not ("Pending" or "Failed"))
                throw new InvalidOperationException("Chỉ có thể chạy yêu cầu AI đang Pending hoặc Failed.");

            request.Status = "Running";
            request.ErrorMessage = null;
            request.StartedAt = DateTime.UtcNow;
            request.CompletedAt = null;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        try
        {
            var output = await _provider.GenerateAsync(
                request.ModelName,
                request.TaskType,
                request.InputData,
                cancellationToken);

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var current = await _db.AIRequests.FirstAsync(x => x.Id == requestId, cancellationToken);
            if (current.Status != "Running")
                throw new InvalidOperationException("Trạng thái yêu cầu AI đã thay đổi trong lúc suy luận.");

            var result = new AIResult
            {
                AIRequestId = requestId,
                ResultType = current.TaskType,
                OutputData = output,
                Explanation = "Kết quả được tạo bởi mô hình Ollama đã cấu hình. Cần nhân viên có thẩm quyền rà soát trước khi áp dụng vào vận hành."
            };
            _db.AIResults.Add(result);
            current.Status = "Completed";
            current.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var current = await _db.AIRequests.FirstOrDefaultAsync(x => x.Id == requestId, cancellationToken);
            if (current is not null && current.Status == "Running")
            {
                current.Status = "Failed";
                current.ErrorMessage = ex.Message.Length <= 1000 ? ex.Message : ex.Message[..1000];
                current.CompletedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
            }

            throw;
        }
    }
}
