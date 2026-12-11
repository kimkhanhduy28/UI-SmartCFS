using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Identity.DTOs;
using UI.SmartCFS.Application.Features.Identity.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/identity")]
[Authorize(Roles = "ADMIN")]
public sealed class IdentityManagementController : ControllerBase
{
    private readonly IIdentityManagementService _identityService;

    public IdentityManagementController(IIdentityManagementService identityService)
    {
        _identityService = identityService;
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken)
    {
        return Ok(await _identityService.GetUsersAsync(cancellationToken));
    }

    [HttpPatch("users/{userId:guid}/status")]
    public async Task<IActionResult> SetUserStatus(
        Guid userId,
        [FromBody] SetUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        await _identityService.SetUserStatusAsync(userId, request.IsActive, cancellationToken);
        return NoContent();
    }

    [HttpPut("users/{userId:guid}/roles")]
    public async Task<IActionResult> SetUserRoles(
        Guid userId,
        [FromBody] SetUserRolesRequest request,
        CancellationToken cancellationToken)
    {
        await _identityService.SetUserRolesAsync(userId, request.RoleIds, cancellationToken);
        return NoContent();
    }

    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles(CancellationToken cancellationToken)
    {
        return Ok(await _identityService.GetRolesAsync(cancellationToken));
    }

    [HttpGet("permissions")]
    public async Task<IActionResult> GetPermissions(CancellationToken cancellationToken)
    {
        return Ok(await _identityService.GetPermissionsAsync(cancellationToken));
    }

    [HttpPut("roles/{roleId:guid}/permissions")]
    public async Task<IActionResult> SetRolePermissions(
        Guid roleId,
        [FromBody] SetRolePermissionsRequest request,
        CancellationToken cancellationToken)
    {
        await _identityService.SetRolePermissionsAsync(roleId, request.PermissionIds, cancellationToken);
        return NoContent();
    }
}
