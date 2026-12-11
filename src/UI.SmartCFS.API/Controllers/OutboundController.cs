using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Outbound.DTOs;
using UI.SmartCFS.Application.Features.Outbound.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/outbound")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class OutboundController : ControllerBase
{
    private readonly IOutboundService _service;
    public OutboundController(IOutboundService service) => _service = service;
    private Guid? CurrentUserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet("orders")]
    public async Task<IActionResult> GetOrders([FromQuery] string? status, [FromQuery] Guid? customerId, CancellationToken ct) =>
        Ok(await _service.GetOrdersAsync(status, customerId, ct));
    [HttpPost("orders")]
    public async Task<IActionResult> CreateOrder(CreateOutboundOrderRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateOrderAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPatch("orders/{id:guid}/status")]
    public async Task<IActionResult> UpdateOrderStatus(Guid id, [FromBody] string status, CancellationToken ct)
    { try { var x = await _service.UpdateOrderStatusAsync(id, status, CurrentUserId, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("picking-tasks")]
    public async Task<IActionResult> GetPickingTasks([FromQuery] Guid? orderId, [FromQuery] string? status, CancellationToken ct) =>
        Ok(await _service.GetPickingTasksAsync(orderId, status, ct));
    [HttpPost("picking-tasks")]
    public async Task<IActionResult> CreatePickingTask(CreatePickingTaskRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreatePickingTaskAsync(r, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPost("picking-tasks/{id:guid}/complete")]
    public async Task<IActionResult> CompletePickingTask(Guid id, CompletePickingTaskRequest r, CancellationToken ct)
    { try { var x = await _service.CompletePickingTaskAsync(id, r, CurrentUserId, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpPost("picking-tasks/{id:guid}/cancel")]
    public async Task<IActionResult> CancelPickingTask(Guid id, CancellationToken ct)
    { try { var x = await _service.CancelPickingTaskAsync(id, CurrentUserId, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("inspections")]
    public async Task<IActionResult> GetInspections([FromQuery] Guid? orderId, CancellationToken ct) =>
        Ok(await _service.GetInspectionsAsync(orderId, ct));
    [HttpPost("inspections")]
    public async Task<IActionResult> CreateInspection(CreateOutboundInspectionRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateInspectionAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("release-checks")]
    public async Task<IActionResult> GetReleaseChecks([FromQuery] Guid? orderId, CancellationToken ct) =>
        Ok(await _service.GetReleaseChecksAsync(orderId, ct));
    [HttpPost("release-checks")]
    public async Task<IActionResult> CreateReleaseCheck(CreateReleaseCheckRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateReleaseCheckAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("handovers")]
    public async Task<IActionResult> GetHandovers([FromQuery] Guid? orderId, CancellationToken ct) =>
        Ok(await _service.GetHandoversAsync(orderId, ct));
    [HttpPost("handovers")]
    public async Task<IActionResult> CreateHandover(CreateCargoHandoverRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateHandoverAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
}
