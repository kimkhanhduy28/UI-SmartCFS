using System.ComponentModel.DataAnnotations;

namespace UI.SmartCFS.Application.Features.Identity.DTOs;

public sealed class SetRolePermissionsRequest
{
    [Required]
    public List<Guid> PermissionIds { get; set; } = [];
}
