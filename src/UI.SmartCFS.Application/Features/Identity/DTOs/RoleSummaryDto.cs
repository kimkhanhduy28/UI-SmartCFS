namespace UI.SmartCFS.Application.Features.Identity.DTOs;

public sealed class RoleSummaryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public List<string> Permissions { get; set; } = [];
}
