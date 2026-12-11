using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/documents/ocr")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class DocumentOcrController : ControllerBase
{
    private readonly IHttpClientFactory _clients;
    private readonly IConfiguration _configuration;

    public DocumentOcrController(IHttpClientFactory clients, IConfiguration configuration)
    {
        _clients = clients;
        _configuration = configuration;
    }

    [HttpPost]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> Recognize(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length <= 0)
            return BadRequest(new { message = "Vui lòng chọn tệp chứng từ." });
        if (file.Length > 20 * 1024 * 1024)
            return BadRequest(new { message = "Tệp vượt quá giới hạn 20 MB." });

        var baseUrl = _configuration["DocumentOcr:BaseUrl"] ?? "http://127.0.0.1:8001";
        using var content = new MultipartFormDataContent();
        await using var stream = file.OpenReadStream();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);
        content.Add(fileContent, "file", Path.GetFileName(file.FileName));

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
