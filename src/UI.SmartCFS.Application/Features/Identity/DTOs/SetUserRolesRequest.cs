using System.ComponentModel.DataAnnotations;

namespace UI.SmartCFS.Application.Features.Identity.DTOs;

public sealed class SetUserRolesRequest
{
    [Required]
    public List<Guid> RoleIds { get; set; } = [];
}
