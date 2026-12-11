using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.MasterData.DTOs;
using UI.SmartCFS.Application.Features.MasterData.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/master-data")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class MasterDataController : ControllerBase
{
    private readonly IMasterDataService _service;
    public MasterDataController(IMasterDataService service) => _service = service;

    [HttpGet("customers")]
    public async Task<IActionResult> GetCustomers(CancellationToken ct) =>
        Ok(await _service.GetCustomersAsync(ct));

    [HttpPost("customers")]
    public async Task<IActionResult> CreateCustomer(CreateCustomerRequest request, CancellationToken ct)
    {
        try { return CreatedAtAction(nameof(GetCustomers), await _service.CreateCustomerAsync(request, ct)); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPut("customers/{id:guid}")]
    public async Task<IActionResult> UpdateCustomer(Guid id, UpdateCustomerRequest request, CancellationToken ct)
    {
        try
        {
            var result = await _service.UpdateCustomerAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpDelete("customers/{id:guid}")]
    public async Task<IActionResult> DeleteCustomer(Guid id, CancellationToken ct)
    {
        try { return await _service.DeleteCustomerAsync(id, ct) ? NoContent() : NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("warehouses")]
    public async Task<IActionResult> GetWarehouses(CancellationToken ct) =>
        Ok(await _service.GetWarehousesAsync(ct));

    [HttpPost("warehouses")]
    public async Task<IActionResult> CreateWarehouse(CreateWarehouseRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.CreateWarehouseAsync(request, ct)); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPut("warehouses/{id:guid}")]
    public async Task<IActionResult> UpdateWarehouse(Guid id, UpdateWarehouseRequest request, CancellationToken ct)
    {
        try
        {
            var result = await _service.UpdateWarehouseAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpDelete("warehouses/{id:guid}")]
    public async Task<IActionResult> DeleteWarehouse(Guid id, CancellationToken ct)
    {
        try { return await _service.DeleteWarehouseAsync(id, ct) ? NoContent() : NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("zones")]
    public async Task<IActionResult> GetZones([FromQuery] Guid? warehouseId, CancellationToken ct) =>
        Ok(await _service.GetWarehouseZonesAsync(warehouseId, ct));

    [HttpPost("zones")]
    public async Task<IActionResult> CreateZone(CreateWarehouseZoneRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.CreateWarehouseZoneAsync(request, ct)); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPut("zones/{id:guid}")]
    public async Task<IActionResult> UpdateZone(Guid id, UpdateWarehouseZoneRequest request, CancellationToken ct)
    {
        try
        {
            var result = await _service.UpdateWarehouseZoneAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpDelete("zones/{id:guid}")]
    public async Task<IActionResult> DeleteZone(Guid id, CancellationToken ct)
    {
        try { return await _service.DeleteWarehouseZoneAsync(id, ct) ? NoContent() : NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("locations")]
    public async Task<IActionResult> GetLocations([FromQuery] Guid? zoneId, CancellationToken ct) =>
        Ok(await _service.GetWarehouseLocationsAsync(zoneId, ct));

    [HttpPost("locations")]
    public async Task<IActionResult> CreateLocation(CreateWarehouseLocationRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.CreateWarehouseLocationAsync(request, ct)); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPut("locations/{id:guid}")]
    public async Task<IActionResult> UpdateLocation(Guid id, UpdateWarehouseLocationRequest request, CancellationToken ct)
    {
        try
        {
            var result = await _service.UpdateWarehouseLocationAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpDelete("locations/{id:guid}")]
    public async Task<IActionResult> DeleteLocation(Guid id, CancellationToken ct)
    {
        try { return await _service.DeleteWarehouseLocationAsync(id, ct) ? NoContent() : NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
}
