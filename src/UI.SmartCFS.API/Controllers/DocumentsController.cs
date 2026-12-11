using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Documents.DTOs;
using UI.SmartCFS.Application.Features.Documents.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/documents")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class DocumentsController : ControllerBase
{
    private readonly IDocumentService _service;
    public DocumentsController(IDocumentService service) => _service = service;
    private Guid? CurrentUserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid? shipmentId, [FromQuery] Guid? cargoId,
        [FromQuery] Guid? outboundOrderId, [FromQuery] string? status, CancellationToken ct) =>
        Ok(await _service.GetDocumentsAsync(shipmentId, cargoId, outboundOrderId, status, ct));
    [HttpPost]
    public async Task<IActionResult> Create(CreateCargoDocumentRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateDocumentAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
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
