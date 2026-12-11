using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Inspection.DTOs;
using UI.SmartCFS.Application.Features.Inspection.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/inspection")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class InspectionController : ControllerBase
{
    private readonly IInspectionService _service;
    public InspectionController(IInspectionService service) => _service = service;
    private Guid? CurrentUserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet("cargo-inspections")]
    public async Task<IActionResult> GetInspections([FromQuery] Guid? cargoId, CancellationToken ct) =>
        Ok(await _service.GetInspectionsAsync(cargoId, ct));
    [HttpPost("cargo-inspections")]
    public async Task<IActionResult> CreateInspection(CreateCargoInspectionRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateInspectionAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("discrepancies")]
    public async Task<IActionResult> GetDiscrepancies([FromQuery] Guid? cargoId, [FromQuery] string? status, CancellationToken ct) =>
        Ok(await _service.GetDiscrepanciesAsync(cargoId, status, ct));
    [HttpPost("discrepancies")]
    public async Task<IActionResult> CreateDiscrepancy(CreateCargoDiscrepancyRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateDiscrepancyAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPost("discrepancies/{id:guid}/resolve")]
    public async Task<IActionResult> ResolveDiscrepancy(Guid id, [FromBody] string resolutionNotes, CancellationToken ct)
    { try { var x = await _service.ResolveDiscrepancyAsync(id, resolutionNotes, CurrentUserId, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("holds")]
    public async Task<IActionResult> GetHolds([FromQuery] Guid? cargoId, [FromQuery] bool activeOnly = false, CancellationToken ct = default) =>
        Ok(await _service.GetHoldsAsync(cargoId, activeOnly, ct));
    [HttpPost("holds")]
    public async Task<IActionResult> CreateHold(CreateCargoHoldRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateHoldAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPost("holds/{id:guid}/release")]
    public async Task<IActionResult> ReleaseHold(Guid id, ReleaseCargoHoldRequest r, CancellationToken ct)
    { try { var x = await _service.ReleaseHoldAsync(id, r, CurrentUserId, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
}
