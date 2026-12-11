using System.ComponentModel.DataAnnotations;

namespace UI.SmartCFS.Application.Features.Identity.DTOs;

public class LoginRequest
{
    [Required, StringLength(254)]
    public string UsernameOrEmail { get; set; } = string.Empty;

    [Required, StringLength(128)]
    public string Password { get; set; } = string.Empty;
}
