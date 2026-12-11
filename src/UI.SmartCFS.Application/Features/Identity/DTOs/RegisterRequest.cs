using System.ComponentModel.DataAnnotations;

namespace UI.SmartCFS.Application.Features.Identity.DTOs;

public class RegisterRequest
{
    [Required, StringLength(50, MinimumLength = 3)]
    public string Username { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(128, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 1)]
    public string FullName { get; set; } = string.Empty;
}
