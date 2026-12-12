using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Inbound.DTOs;
using UI.SmartCFS.Application.Features.Inbound.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/inbound")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class InboundController : ControllerBase
{
    private readonly IInboundService _service;
    public InboundController(IInboundService service) => _service = service;

    [HttpGet("shipments")]
    public async Task<IActionResult> GetShipments(CancellationToken ct) => Ok(await _service.GetShipmentsAsync(ct));
    [HttpPost("shipments")]
    public async Task<IActionResult> CreateShipment(CreateShipmentRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateShipmentAsync(r, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPut("shipments/{id:guid}")]
    public async Task<IActionResult> UpdateShipment(Guid id, UpdateShipmentRequest r, CancellationToken ct)
    { try { var x = await _service.UpdateShipmentAsync(id, r, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpDelete("shipments/{id:guid}")]
    public async Task<IActionResult> DeleteShipment(Guid id, CancellationToken ct)
    { try { return await _service.DeleteShipmentAsync(id, ct) ? NoContent() : NotFound(); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("containers")]
    public async Task<IActionResult> GetContainers(CancellationToken ct) => Ok(await _service.GetContainersAsync(ct));
    [HttpPost("containers")]
    public async Task<IActionResult> CreateContainer(CreateContainerRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateContainerAsync(r, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPut("containers/{id:guid}")]
    public async Task<IActionResult> UpdateContainer(Guid id, UpdateContainerRequest r, CancellationToken ct)
    { try { var x = await _service.UpdateContainerAsync(id, r, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpDelete("containers/{id:guid}")]
    public async Task<IActionResult> DeleteContainer(Guid id, CancellationToken ct)
    { try { return await _service.DeleteContainerAsync(id, ct) ? NoContent() : NotFound(); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("bills-of-lading")]
    public async Task<IActionResult> GetBills([FromQuery] Guid? shipmentId, CancellationToken ct) => Ok(await _service.GetBillsOfLadingAsync(shipmentId, ct));
    [HttpPost("bills-of-lading")]
    public async Task<IActionResult> CreateBill(CreateBillOfLadingRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateBillOfLadingAsync(r, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPut("bills-of-lading/{id:guid}")]
    public async Task<IActionResult> UpdateBill(Guid id, UpdateBillOfLadingRequest r, CancellationToken ct)
    { try { var x = await _service.UpdateBillOfLadingAsync(id, r, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpDelete("bills-of-lading/{id:guid}")]
    public async Task<IActionResult> DeleteBill(Guid id, CancellationToken ct)
    { try { return await _service.DeleteBillOfLadingAsync(id, ct) ? NoContent() : NotFound(); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("receipts")]
    public async Task<IActionResult> GetReceipts([FromQuery] Guid? shipmentId, CancellationToken ct) => Ok(await _service.GetReceiptsAsync(shipmentId, ct));
    [HttpPost("receipts")]
    public async Task<IActionResult> CreateReceipt(CreateInboundReceiptRequest r, CancellationToken ct)
    {
        Guid? userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        try { return Ok(await _service.CreateReceiptAsync(r, userId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }
    [HttpPut("receipts/{id:guid}")]
    public async Task<IActionResult> UpdateReceipt(Guid id, UpdateInboundReceiptRequest r, CancellationToken ct)
    { try { var x = await _service.UpdateReceiptAsync(id, r, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpGet("receipts/{id:guid}/reconciliation")]
    public async Task<IActionResult> GetReceiptReconciliation(Guid id, CancellationToken ct)
    {
        var result = await _service.GetReceiptReconciliationAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("receipts/{id:guid}/putaway")]
    public async Task<IActionResult> PutawayReceipt(Guid id, PutawayInboundReceiptRequest request, CancellationToken ct)
    {
        Guid? userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userIdValue) ? userIdValue : null;
        try { var result = await _service.PutawayReceiptAsync(id, request, userId, ct); return result is null ? NotFound() : Ok(result); }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }

    [HttpDelete("receipts/{id:guid}")]
    public async Task<IActionResult> DeleteReceipt(Guid id, CancellationToken ct)
    { try { return await _service.DeleteReceiptAsync(id, ct) ? NoContent() : NotFound(); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }

    [HttpGet("cargo/{cargoCode}/traceability")]
    public async Task<IActionResult> GetCargoTraceability(string cargoCode, CancellationToken ct)
    {
        try { var result = await _service.GetCargoTraceabilityAsync(cargoCode, ct); return result is null ? NotFound() : Ok(result); }
        catch (InvalidOperationException e) { return BadRequest(new { message = e.Message }); }
    }

    [HttpGet("cargo")]
    public async Task<IActionResult> GetCargo([FromQuery] Guid? shipmentId, CancellationToken ct) => Ok(await _service.GetCargoAsync(shipmentId, ct));
    [HttpPost("cargo")]
    public async Task<IActionResult> CreateCargo(CreateCargoRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateCargoAsync(r, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpPut("cargo/{id:guid}")]
    public async Task<IActionResult> UpdateCargo(Guid id, UpdateCargoRequest r, CancellationToken ct)
    { try { var x = await _service.UpdateCargoAsync(id, r, ct); return x is null ? NotFound() : Ok(x); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpDelete("cargo/{id:guid}")]
    public async Task<IActionResult> DeleteCargo(Guid id, CancellationToken ct)
    { try { return await _service.DeleteCargoAsync(id, ct) ? NoContent() : NotFound(); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
}
