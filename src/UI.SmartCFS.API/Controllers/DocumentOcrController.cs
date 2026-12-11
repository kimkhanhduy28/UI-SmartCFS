using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Documents.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Documents;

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

    public DocumentOcrController(IHttpClientFactory clients, IConfiguration configuration,
        IDocumentService documents, IDocumentFileStorage storage)
    {
        _clients = clients;
        _configuration = configuration;
        _documents = documents;
        _storage = storage;
    }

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
        return await SendToOcrAsync(content, ct);
    }

    [HttpPost("ocr")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> RecognizeUpload(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length <= 0)
            return BadRequest(new { message = "Vui lòng chọn tệp chứng từ." });
        if (file.Length > 20 * 1024 * 1024)
            return BadRequest(new { message = "Tệp vượt quá giới hạn 20 MB." });

        using var content = new MultipartFormDataContent();
        await using var stream = file.OpenReadStream();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);
        content.Add(fileContent, "file", Path.GetFileName(file.FileName));
        return await SendToOcrAsync(content, ct);
    }

    private async Task<IActionResult> SendToOcrAsync(MultipartFormDataContent content, CancellationToken ct)
    {
        var baseUrl = _configuration["DocumentOcr:BaseUrl"] ?? "http://127.0.0.1:8001";
        try
        {
            var client = _clients.CreateClient("DocumentOcr");
            using var response = await client.PostAsync($"{baseUrl.TrimEnd('/')}/ocr", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            return new ContentResult
            {
                StatusCode = (int)response.StatusCode,
                ContentType = "application/json; charset=utf-8",
                Content = body
            };
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Dịch vụ OCR chưa hoạt động. Hãy khởi động Python OCR service." });
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout,
                new { message = "Dịch vụ OCR xử lý quá thời gian cho phép." });
        }
    }
}
