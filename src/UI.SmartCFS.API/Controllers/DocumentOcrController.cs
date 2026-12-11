using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.AI;
using UI.SmartCFS.Application.Features.Documents.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Documents;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/documents")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class DocumentOcrController : ControllerBase
{
    private readonly IHttpClientFactory _clients;
    private readonly IConfiguration _configuration;
    private readonly IDocumentService _documents;
    private readonly IDocumentFileStorage _storage;
    private readonly AppDbContext _db;

    public DocumentOcrController(IHttpClientFactory clients, IConfiguration configuration,
        IDocumentService documents, IDocumentFileStorage storage, AppDbContext db)
    {
        _clients = clients;
        _configuration = configuration;
        _documents = documents;
        _storage = storage;
        _db = db;
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpPost("{id:guid}/ocr")]
    public async Task<IActionResult> RecognizeStoredDocument(Guid id, CancellationToken ct)
    {
        var document = await _documents.GetDocumentAsync(id, ct);
        if (document is null) return NotFound(new { message = "Không tìm thấy hồ sơ chứng từ." });
        if (string.IsNullOrWhiteSpace(document.FilePath) || string.IsNullOrWhiteSpace(document.FileName))
            return Conflict(new { message = "Hồ sơ chưa có tệp. Hãy tải tệp lên trước khi chạy OCR." });
        var extension = Path.GetExtension(document.FileName).ToLowerInvariant();
        var supported = new[] { ".pdf", ".png", ".jpg", ".jpeg", ".tif", ".tiff" };
        if (!supported.Contains(extension))
            return BadRequest(new { message = "OCR chỉ hỗ trợ PDF, PNG, JPG và TIFF. Tệp gốc vẫn được lưu trong hồ sơ." });
        if (document.FileSize > 20 * 1024 * 1024)
            return BadRequest(new { message = "Tệp vượt quá giới hạn OCR 20 MB." });

        await using var stream = await _storage.OpenReadAsync(document.FilePath, ct);
        if (stream is null) return NotFound(new { message = "Không tìm thấy tệp trong kho lưu trữ." });

        using var content = new MultipartFormDataContent();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(document.FileType) ? "application/octet-stream" : document.FileType);
        content.Add(fileContent, "file", Path.GetFileName(document.FileName));
        return await SendToOcrAsync(content, id, document.FileName, ct);
    }

    [HttpPost("ocr")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> RecognizeUpload(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length <= 0)
            return BadRequest(new { message = "Vui lòng chọn tệp chứng từ." });
        if (file.Length > 20 * 1024 * 1024)
            return BadRequest(new { message = "Tệp vượt quá giới hạn 20 MB." });
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!new[] { ".pdf", ".png", ".jpg", ".jpeg", ".tif", ".tiff" }.Contains(extension))
            return BadRequest(new { message = "OCR chỉ hỗ trợ PDF, PNG, JPG và TIFF." });

        using var content = new MultipartFormDataContent();
        await using var stream = file.OpenReadStream();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);
        content.Add(fileContent, "file", Path.GetFileName(file.FileName));
        return await SendToOcrAsync(content, null, Path.GetFileName(file.FileName), ct);
    }

    [HttpGet("{id:guid}/ocr-history")]
    public async Task<IActionResult> GetOcrHistory(Guid id, CancellationToken ct)
    {
        if (await _documents.GetDocumentAsync(id, ct) is null) return NotFound();
        var marker = id.ToString();
        var requests = await _db.AIRequests.AsNoTracking()
            .Where(x => x.TaskType == "DocumentOCR" && x.InputData != null && x.InputData.Contains(marker))
            .OrderByDescending(x => x.RequestedAt)
            .Take(50)
            .ToListAsync(ct);
        var ids = requests.Select(x => x.Id).ToArray();
        var results = await _db.AIResults.AsNoTracking().Where(x => ids.Contains(x.AIRequestId)).ToListAsync(ct);
        return Ok(requests.Select(request => new
        {
            request.Id, request.RequestCode, request.ModelName, request.Status,
            request.RequestedAt, request.CompletedAt, request.ErrorMessage,
            result = results.Where(x => x.AIRequestId == request.Id)
                .OrderByDescending(x => x.GeneratedAt)
                .Select(x => new { x.Id, x.ResultType, x.OutputData, x.ConfidenceScore, x.Explanation, x.GeneratedAt })
                .FirstOrDefault()
        }));
    }

    private async Task<IActionResult> SendToOcrAsync(MultipartFormDataContent content,
        Guid? documentId, string fileName, CancellationToken ct)
    {
        var request = new AIRequest
        {
            RequestCode = "OCR-" + Guid.NewGuid().ToString("N"),
            ModelName = "PaddleOCR",
            TaskType = "DocumentOCR",
            InputData = JsonSerializer.Serialize(new { documentId, fileName }),
            RequestedBy = CurrentUserId,
            Status = "Processing",
            StartedAt = DateTime.UtcNow
        };
        _db.AIRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        var baseUrl = _configuration["DocumentOcr:BaseUrl"] ?? "http://127.0.0.1:8001";
        try
        {
            var client = _clients.CreateClient("DocumentOcr");
            using var response = await client.PostAsync($"{baseUrl.TrimEnd('/')}/ocr", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode)
            {
                request.Status = "Completed";
                request.CompletedAt = DateTime.UtcNow;
                _db.AIResults.Add(new AIResult
                {
                    AIRequestId = request.Id,
                    ResultType = "DocumentOCR",
                    OutputData = body,
                    Status = "Completed",
                    GeneratedAt = DateTime.UtcNow
                });
            }
            else
            {
                request.Status = "Failed";
                request.ErrorMessage = $"OCR service returned HTTP {(int)response.StatusCode}.";
                request.CompletedAt = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(ct);
            return new ContentResult
            {
                StatusCode = (int)response.StatusCode,
                ContentType = "application/json; charset=utf-8",
                Content = body
            };
        }
        catch (HttpRequestException)
        {
            request.Status = "Failed";
            request.ErrorMessage = "OCR service is unavailable.";
            request.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Dịch vụ OCR chưa hoạt động. Hãy khởi động Python OCR service.", requestId = request.Id });
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            request.Status = "Failed";
            request.ErrorMessage = "OCR processing timed out.";
            request.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return StatusCode(StatusCodes.Status504GatewayTimeout,
                new { message = "Dịch vụ OCR xử lý quá thời gian cho phép.", requestId = request.Id });
        }
    }
}
