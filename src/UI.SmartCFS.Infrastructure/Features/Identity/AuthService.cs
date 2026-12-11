using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using UI.SmartCFS.Application.Features.Identity.DTOs;
using UI.SmartCFS.Application.Features.Identity.Interfaces;
using UI.SmartCFS.Domain.Entities.Identity;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Identity;

public class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;

    public AuthService(AppDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var username = request.Username.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var fullName = request.FullName.Trim();

        if (username.Length < 3 || username.Length > 50)
            throw new InvalidOperationException("Tên đăng nhập phải có từ 3 đến 50 ký tự.");

        if (string.IsNullOrWhiteSpace(fullName))
            throw new InvalidOperationException("Họ và tên không được để trống.");

        if (request.Password.Length < 8)
            throw new InvalidOperationException("Mật khẩu phải có ít nhất 8 ký tự.");

        var normalizedUsername = username.ToUpperInvariant();
        var existingUser = await _context.Users.AnyAsync(x =>
            x.Username.ToUpper() == normalizedUsername ||
            x.Email.ToLower() == email);

        if (existingUser)
            throw new InvalidOperationException("Tên đăng nhập hoặc email đã được sử dụng.");

        var customerRole = await _context.Roles
            .FirstOrDefaultAsync(x => x.Name == "CUSTOMER" && x.IsActive);

        if (customerRole is null)
            throw new InvalidOperationException("Chưa khởi tạo vai trò CUSTOMER. Vui lòng thử lại sau.");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            FullName = fullName,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Users.Add(user);
        _context.UserRoles.Add(new UserRole
        {
            UserId = user.Id,
            RoleId = customerRole.Id,
            AssignedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        return await CreateAuthResponseAsync(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var usernameOrEmail = request.UsernameOrEmail.Trim();

        var user = await _context.Users.FirstOrDefaultAsync(x =>
            x.Username.ToUpper() == usernameOrEmail.ToUpper() ||
            x.Email.ToLower() == usernameOrEmail.ToLower());

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            throw new InvalidOperationException("Tên đăng nhập, email hoặc mật khẩu không chính xác.");

        if (!user.IsActive)
            throw new InvalidOperationException("Tài khoản đã bị vô hiệu hóa.");

        return await CreateAuthResponseAsync(user);
    }

    private async Task<AuthResponse> CreateAuthResponseAsync(User user)
    {
        var expiresAt = DateTime.UtcNow.AddHours(1);

        var roles = await _context.UserRoles
            .Where(x => x.UserId == user.Id && x.Role.IsActive)
            .Select(x => x.Role.Name)
            .Distinct()
            .ToListAsync();

        var permissions = await _context.RolePermissions
            .Where(x => roles.Contains(x.Role.Name))
            .Select(x => x.Permission.Code)
            .Distinct()
            .ToListAsync();

        var token = GenerateAccessToken(user, roles, permissions, expiresAt);

        return new AuthResponse
        {
            UserId = user.Id,
            Username = user.Username,
            Email = user.Email,
            FullName = user.FullName,
            AccessToken = token,
            ExpiresAt = expiresAt
        };
    }

    private string GenerateAccessToken(
        User user,
        IReadOnlyCollection<string> roles,
        IReadOnlyCollection<string> permissions,
        DateTime expiresAt)
    {
        var jwtKey = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");
        var jwtIssuer = _configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Issuer.");
        var jwtAudience = _configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Audience.");

        byte[] keyBytes;
        try
        {
            keyBytes = Convert.FromBase64String(jwtKey);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Jwt:Key phải là chuỗi Base64 hợp lệ.");
        }

        if (keyBytes.Length < 32)
            throw new InvalidOperationException("Jwt:Key phải có ít nhất 256 bit.");

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email)
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: jwtIssuer,
            audience: jwtAudience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
