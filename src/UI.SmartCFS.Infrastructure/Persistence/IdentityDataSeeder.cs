using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using UI.SmartCFS.Domain.Entities.Identity;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Persistence;

public static class IdentityDataSeeder
{
    public static async Task SeedAsync(AppDbContext context, IConfiguration configuration)
    {
        var now = DateTime.UtcNow;

        var roleDefinitions = new[]
        {
            new Role { Name = "ADMIN", Description = "Quản trị toàn hệ thống", CreatedAt = now },
            new Role { Name = "MANAGER", Description = "Quản lý vận hành kho", CreatedAt = now },
            new Role { Name = "STAFF", Description = "Nhân viên vận hành", CreatedAt = now },
            new Role { Name = "CUSTOMER", Description = "Khách hàng sử dụng hệ thống", CreatedAt = now }
        };

        foreach (var role in roleDefinitions)
        {
            var exists = await context.Roles.AnyAsync(x => x.Name == role.Name);
            if (!exists)
            {
                context.Roles.Add(role);
            }
        }

        var permissionDefinitions = new[]
        {
            ("identity.users.read", "Xem người dùng"),
            ("identity.users.manage", "Quản lý người dùng"),
            ("identity.roles.read", "Xem vai trò"),
            ("identity.roles.manage", "Quản lý vai trò"),
            ("masterdata.read", "Xem dữ liệu danh mục"),
            ("masterdata.manage", "Quản lý dữ liệu danh mục"),
            ("inbound.read", "Xem nghiệp vụ nhập kho"),
            ("inbound.manage", "Quản lý nghiệp vụ nhập kho"),
            ("inventory.read", "Xem tồn kho"),
            ("inventory.manage", "Quản lý tồn kho"),
            ("inspection.read", "Xem kiểm tra hàng hóa"),
            ("inspection.manage", "Quản lý kiểm tra hàng hóa"),
            ("outbound.read", "Xem nghiệp vụ xuất kho"),
            ("outbound.manage", "Quản lý nghiệp vụ xuất kho"),
            ("documents.read", "Xem chứng từ"),
            ("documents.manage", "Quản lý chứng từ"),
            ("billing.read", "Xem hóa đơn và công nợ"),
            ("billing.manage", "Quản lý hóa đơn và thanh toán"),
            ("ai.read", "Xem kết quả AI"),
            ("ai.manage", "Quản lý tác vụ AI"),
            ("audit.read", "Xem nhật ký hệ thống")
        };

        foreach (var (code, name) in permissionDefinitions)
        {
            var exists = await context.Permissions.AnyAsync(x => x.Code == code);
            if (!exists)
            {
                context.Permissions.Add(new Permission
                {
                    Code = code,
                    Name = name,
                    Description = name,
                    CreatedAt = now
                });
            }
        }

        await context.SaveChangesAsync();

        var adminRole = await context.Roles.FirstAsync(x => x.Name == "ADMIN");
        var allPermissions = await context.Permissions.ToListAsync();
        foreach (var permission in allPermissions)
        {
            var exists = await context.RolePermissions.AnyAsync(x =>
                x.RoleId == adminRole.Id && x.PermissionId == permission.Id);

            if (!exists)
            {
                context.RolePermissions.Add(new RolePermission
                {
                    RoleId = adminRole.Id,
                    PermissionId = permission.Id
                });
            }
        }

        await context.SaveChangesAsync();

        // Optional first administrator bootstrap. Secrets must be supplied via User Secrets or environment variables.
        var adminUsername = configuration["BootstrapAdmin:Username"]?.Trim();
        var adminEmail = configuration["BootstrapAdmin:Email"]?.Trim().ToLowerInvariant();
        var adminFullName = configuration["BootstrapAdmin:FullName"]?.Trim();
        var adminPassword = configuration["BootstrapAdmin:Password"];

        if (!string.IsNullOrWhiteSpace(adminUsername) &&
            !string.IsNullOrWhiteSpace(adminEmail) &&
            !string.IsNullOrWhiteSpace(adminFullName) &&
            !string.IsNullOrWhiteSpace(adminPassword) &&
            adminPassword.Length >= 12)
        {
            var adminRoleForBootstrap = await context.Roles.FirstAsync(x => x.Name == "ADMIN");
            var existingAdmin = await context.UserRoles
                .AnyAsync(x => x.RoleId == adminRoleForBootstrap.Id);

            if (!existingAdmin)
            {
                var identityConflict = await context.Users.AnyAsync(x =>
                    x.Username.ToUpper() == adminUsername.ToUpper() ||
                    x.Email.ToLower() == adminEmail);

                if (identityConflict)
                    throw new InvalidOperationException("Bootstrap administrator username/email conflicts with an existing account.");

                var adminUser = new User
                {
                    Username = adminUsername,
                    Email = adminEmail,
                    FullName = adminFullName,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                context.Users.Add(adminUser);
                context.UserRoles.Add(new UserRole
                {
                    UserId = adminUser.Id,
                    RoleId = adminRoleForBootstrap.Id,
                    AssignedAt = now
                });
                await context.SaveChangesAsync();
            }
        }
    }
}
