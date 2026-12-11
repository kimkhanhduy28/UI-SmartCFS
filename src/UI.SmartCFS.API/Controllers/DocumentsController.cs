using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Documents.DTOs;
using UI.SmartCFS.Application.Features.Documents.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Documents;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/documents")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class DocumentsController : ControllerBase
{
    private readonly IDocumentService _service;
    private readonly IDocumentFileStorage _storage;
    public DocumentsController(IDocumentService service, IDocumentFileStorage storage)
    {
        _service = service;
        _storage = storage;
    }
    private Guid? CurrentUserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid? shipmentId, [FromQuery] Guid? cargoId,
        [FromQuery] Guid? outboundOrderId, [FromQuery] string? status, CancellationToken ct) =>
        Ok(await _service.GetDocumentsAsync(shipmentId, cargoId, outboundOrderId, status, ct));
    [HttpPost]
    public async Task<IActionResult> Create(CreateCargoDocumentRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateDocumentAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPost("{id:guid}/file")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> UploadFile(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length <= 0) return BadRequest(new { message = "Vui lòng chọn tệp không rỗng." });
        if (file.Length > 20 * 1024 * 1024) return BadRequest(new { message = "Tệp vượt quá giới hạn 20 MB." });

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = new[] { ".pdf", ".png", ".jpg", ".jpeg", ".doc", ".docx", ".xls", ".xlsx", ".csv" };
        if (!allowed.Contains(extension)) return BadRequest(new { message = "Định dạng tệp không được hỗ trợ." });

        string? storedPath = null;
        try
        {
            await using var input = file.OpenReadStream();
            storedPath = await _storage.SaveAsync(id, Path.GetFileName(file.FileName), input, ct);
            var document = await _service.AttachUploadedFileAsync(
                id, Path.GetFileName(file.FileName), storedPath,
                string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
                file.Length, CurrentUserId, ct);
            if (document is null)
            {
                await _storage.DeleteAsync(storedPath, ct);
                return NotFound();
            }
            return Ok(document);
        }
        catch (InvalidOperationException e)
        {
            if (storedPath is not null) await _storage.DeleteAsync(storedPath, ct);
            return Conflict(new { message = e.Message });
        }
        catch
        {
            if (storedPath is not null) await _storage.DeleteAsync(storedPath, ct);
            throw;
        }
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> DownloadFile(Guid id, CancellationToken ct)
    {
        var document = await _service.GetDocumentAsync(id, ct);
        if (document is null) return NotFound();
        if (string.IsNullOrWhiteSpace(document.FilePath) || string.IsNullOrWhiteSpace(document.FileName))
            return NotFound(new { message = "Chứng từ chưa có tệp đính kèm." });
        var stream = await _storage.OpenReadAsync(document.FilePath, ct);
        if (stream is null) return NotFound(new { message = "Không tìm thấy tệp trong kho lưu trữ." });
        return File(stream, document.FileType ?? "application/octet-stream", document.FileName, enableRangeProcessing: true);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] string status, CancellationToken ct)
    { try { var x = await _service.UpdateDocumentStatusAsync(id, status, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpGet("{id:guid}/verifications")]
    public async Task<IActionResult> GetVerifications(Guid id, CancellationToken ct)
    { try { return Ok(await _service.GetVerificationsAsync(id, ct)); } catch (InvalidOperationException e) { return NotFound(new { message = e.Message }); } }
    [HttpPost("{id:guid}/verify")]
    public async Task<IActionResult> Verify(Guid id, VerifyDocumentRequest r, CancellationToken ct)
    { try { return Ok(await _service.VerifyDocumentAsync(id, r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpGet("{id:guid}/versions")]
    public async Task<IActionResult> GetVersions(Guid id, CancellationToken ct)
    { try { return Ok(await _service.GetVersionsAsync(id, ct)); } catch (InvalidOperationException e) { return NotFound(new { message = e.Message }); } }
    [HttpPost("{id:guid}/versions")]
    public async Task<IActionResult> AddVersion(Guid id, AddDocumentVersionRequest r, CancellationToken ct)
    { try { return Ok(await _service.AddVersionAsync(id, r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
}
