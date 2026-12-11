using UI.SmartCFS.Application.Features.Identity.DTOs;

namespace UI.SmartCFS.Application.Features.Identity.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);

    Task<AuthResponse> LoginAsync(LoginRequest request);
}