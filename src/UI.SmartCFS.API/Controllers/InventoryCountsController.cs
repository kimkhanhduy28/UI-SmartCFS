using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Inventory.DTOs;
using UI.SmartCFS.Application.Features.Inventory.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/inventory/counts")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class InventoryCountsController : ControllerBase
{
    private readonly IInventoryCountService _service;
    public InventoryCountsController(IInventoryCountService service)=>_service=service;
    private Guid? CurrentUserId=>Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:null;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery]string? status,CancellationToken ct)=>Ok(await _service.GetCountsAsync(status,ct));
    [HttpPost]
    public async Task<IActionResult> Create(CreateInventoryCountRequest r,CancellationToken ct)
    {try{return Ok(await _service.CreateCountAsync(r,CurrentUserId,ct));}catch(InvalidOperationException e){return Conflict(new{message=e.Message});}}
    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id,CancellationToken ct)
    {try{var x=await _service.ApproveCountAsync(id,CurrentUserId,ct);return x is null?NotFound():Ok(x);}catch(InvalidOperationException e){return Conflict(new{message=e.Message});}}
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id,CancellationToken ct)
    {try{var x=await _service.CancelCountAsync(id,CurrentUserId,ct);return x is null?NotFound():Ok(x);}catch(InvalidOperationException e){return Conflict(new{message=e.Message});}}
}
