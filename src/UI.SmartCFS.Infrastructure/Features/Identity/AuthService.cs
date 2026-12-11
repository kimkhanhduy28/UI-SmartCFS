using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using UI.SmartCFS.Application.Features.Identity.DTOs;
using UI.SmartCFS.Application.Features.Identity.Interfaces;
using UI.SmartCFS.Infrastructure.Persistence;
using UI.SmartCFS.Domain.Entities.Identity;

namespace UI.SmartCFS.Infrastructure.Features.Identity;

public class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;

    public AuthService(
        AppDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var existingUser = await _context.Users.AnyAsync(x =>
            x.Username == request.Username ||
            x.Email == request.Email);

        if (existingUser)
        {
            throw new InvalidOperationException(
                "Username hoặc Email đã được sử dụng.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = request.Username.Trim(),
            Email = request.Email.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            FullName = request.FullName.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Users.Add(user);

        await _context.SaveChangesAsync();

        throw new NotImplementedException();
    }

    public Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        throw new NotImplementedException();
    }
}