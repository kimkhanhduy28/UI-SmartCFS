using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Inventory.DTOs;
using UI.SmartCFS.Application.Features.Inventory.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/inventory")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class InventoryController : ControllerBase
{
    private readonly IInventoryService _service;
    public InventoryController(IInventoryService service) => _service = service;

    [HttpGet("balances")]
    public async Task<IActionResult> GetBalances([FromQuery] Guid? locationId, [FromQuery] Guid? cargoId, CancellationToken ct) =>
        Ok(await _service.GetBalancesAsync(locationId, cargoId, ct));

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary([FromQuery] Guid? warehouseId, CancellationToken ct) =>
        Ok(await _service.GetSummaryAsync(warehouseId, ct));

    [HttpGet("movements")]
    public async Task<IActionResult> GetMovements([FromQuery] Guid? cargoId, [FromQuery] DateTime? from,
        [FromQuery] DateTime? to, [FromQuery] string? movementType, [FromQuery] Guid? locationId,
        [FromQuery] string? referenceCode, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.GetMovementsAsync(
                cargoId, from, to, ct, movementType, locationId, referenceCode));
        }
        catch (InvalidOperationException e) { return BadRequest(new { message = e.Message }); }
    }

    [HttpPost("movements")]
    public async Task<IActionResult> CreateMovement(CreateInventoryMovementRequest request, CancellationToken ct)
    {
        Guid? userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        try { return Ok(await _service.CreateMovementAsync(request, userId, ct)); }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }
}
