using System.Data;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Identity.DTOs;
using UI.SmartCFS.Application.Features.Identity.Interfaces;
using UI.SmartCFS.Domain.Entities.Identity;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Identity;

public sealed class IdentityManagementService : IIdentityManagementService
{
    private readonly AppDbContext _context;

    public IdentityManagementService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<UserSummaryDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        var users = await _context.Users
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        var userIds = users.Select(x => x.Id).ToList();
        var roleRows = await _context.UserRoles
            .AsNoTracking()
            .Where(x => userIds.Contains(x.UserId))
            .Select(x => new { x.UserId, RoleName = x.Role.Name })
            .ToListAsync(cancellationToken);

        var rolesByUser = roleRows
            .ToLookup(x => x.UserId, x => x.RoleName);

        return users.Select(user => new UserSummaryDto
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            FullName = user.FullName,
            PhoneNumber = user.PhoneNumber,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            Roles = rolesByUser[user.Id].Distinct().OrderBy(x => x).ToList()
        }).ToList();
    }

    public async Task SetUserStatusAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = await _context.Users.FirstOrDefaultAsync(x => x.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("Không tìm thấy người dùng.");

        if (!isActive)
        {
            var isAdmin = await _context.UserRoles.AnyAsync(x => x.UserId == userId && x.Role.Name == "ADMIN", cancellationToken);
            if (isAdmin)
            {
                var activeAdminCount = await _context.UserRoles.CountAsync(
                    x => x.Role.Name == "ADMIN" && x.User.IsActive, cancellationToken);
                if (activeAdminCount <= 1)
                    throw new InvalidOperationException("Không thể vô hiệu hóa quản trị viên ADMIN cuối cùng.");
            }
        }

        user.IsActive = isActive;
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SetUserRolesAsync(Guid userId, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var userExists = await _context.Users.AnyAsync(x => x.Id == userId, cancellationToken);
        if (!userExists)
            throw new KeyNotFoundException("Không tìm thấy người dùng.");

        var distinctRoleIds = roleIds.Distinct().ToList();
        if (distinctRoleIds.Count == 0)
            throw new InvalidOperationException("Người dùng phải có ít nhất một vai trò.");

        var currentlyAdmin = await _context.UserRoles.AnyAsync(
            x => x.UserId == userId && x.Role.Name == "ADMIN", cancellationToken);
        if (currentlyAdmin)
        {
            var keepsAdmin = await _context.Roles.AnyAsync(
                x => distinctRoleIds.Contains(x.Id) && x.Name == "ADMIN", cancellationToken);
            if (!keepsAdmin)
            {
                var activeAdminCount = await _context.UserRoles.CountAsync(
                    x => x.Role.Name == "ADMIN" && x.User.IsActive, cancellationToken);
                if (activeAdminCount <= 1)
                    throw new InvalidOperationException("Không thể gỡ vai trò ADMIN khỏi quản trị viên cuối cùng.");
            }
        }

        var roles = await _context.Roles
            .Where(x => distinctRoleIds.Contains(x.Id) && x.IsActive)
            .ToListAsync(cancellationToken);

        if (roles.Count != distinctRoleIds.Count)
            throw new InvalidOperationException("Một hoặc nhiều vai trò không tồn tại hoặc đã bị vô hiệu hóa.");

        var current = await _context.UserRoles
            .Where(x => x.UserId == userId)
            .ToListAsync(cancellationToken);

        _context.UserRoles.RemoveRange(current);
        foreach (var roleId in distinctRoleIds)
        {
            _context.UserRoles.Add(new UserRole
            {
                UserId = userId,
                RoleId = roleId,
                AssignedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoleSummaryDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var roles = await _context.Roles.AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

        var permissionRows = await _context.RolePermissions.AsNoTracking()
            .Select(x => new { x.RoleId, x.Permission.Code })
            .ToListAsync(cancellationToken);

        var permissionsByRole = permissionRows
            .ToLookup(x => x.RoleId, x => x.Code);

        return roles.Select(role => new RoleSummaryDto
        {
            Id = role.Id,
            Name = role.Name,
            Description = role.Description,
            IsActive = role.IsActive,
            Permissions = permissionsByRole[role.Id].Distinct().OrderBy(x => x).ToList()
        }).ToList();
    }

    public async Task<IReadOnlyList<PermissionSummaryDto>> GetPermissionsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Permissions
            .AsNoTracking()
            .OrderBy(x => x.Code)
            .Select(x => new PermissionSummaryDto
            {
                Id = x.Id,
                Code = x.Code,
                Name = x.Name,
                Description = x.Description
            })
            .ToListAsync(cancellationToken);
    }

    public async Task SetRolePermissionsAsync(Guid roleId, IReadOnlyCollection<Guid> permissionIds, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var role = await _context.Roles.FirstOrDefaultAsync(x => x.Id == roleId, cancellationToken)
            ?? throw new KeyNotFoundException("Không tìm thấy vai trò.");

        if (role.Name == "ADMIN")
            throw new InvalidOperationException("Không thể thay đổi bộ quyền mặc định của ADMIN.");

        var distinctPermissionIds = permissionIds.Distinct().ToList();
        var permissions = await _context.Permissions
            .Where(x => distinctPermissionIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        if (permissions.Count != distinctPermissionIds.Count)
            throw new InvalidOperationException("Một hoặc nhiều quyền không tồn tại.");

        var current = await _context.RolePermissions
            .Where(x => x.RoleId == roleId)
            .ToListAsync(cancellationToken);

        _context.RolePermissions.RemoveRange(current);
        foreach (var permissionId in distinctPermissionIds)
        {
            _context.RolePermissions.Add(new RolePermission
            {
                RoleId = roleId,
                PermissionId = permissionId
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
