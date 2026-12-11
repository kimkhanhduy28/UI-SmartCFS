using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.Identity;
using UI.SmartCFS.Infrastructure.Features.Identity;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class IdentityWorkflowTests
{
    [Fact]
    public async Task CannotDeactivateTheLastActiveAdmin()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var admin = new User { Username = "admin", Email = "admin@example.test" };
        var adminRole = new Role { Name = "ADMIN" };
        db.AddRange(admin, adminRole);
        db.UserRoles.Add(new UserRole { UserId = admin.Id, RoleId = adminRole.Id });
        await db.SaveChangesAsync();

        var service = new IdentityManagementService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetUserStatusAsync(admin.Id, false));

        Assert.True((await db.Users.SingleAsync()).IsActive);
    }

    [Fact]
    public async Task CanDeactivateAnAdminWhenAnotherActiveAdminExists()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var first = new User { Username = "admin1", Email = "admin1@example.test" };
        var second = new User { Username = "admin2", Email = "admin2@example.test" };
        var adminRole = new Role { Name = "ADMIN" };
        db.AddRange(first, second, adminRole);
        db.UserRoles.AddRange(
            new UserRole { UserId = first.Id, RoleId = adminRole.Id },
            new UserRole { UserId = second.Id, RoleId = adminRole.Id });
        await db.SaveChangesAsync();

        var service = new IdentityManagementService(db);
        await service.SetUserStatusAsync(first.Id, false);

        Assert.False((await db.Users.SingleAsync(x => x.Id == first.Id)).IsActive);
        Assert.True((await db.Users.SingleAsync(x => x.Id == second.Id)).IsActive);
    }

    [Fact]
    public async Task CannotRemoveAdminRoleFromTheLastActiveAdmin()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var admin = new User { Username = "admin", Email = "admin@example.test" };
        var adminRole = new Role { Name = "ADMIN" };
        var staffRole = new Role { Name = "STAFF" };
        db.AddRange(admin, adminRole, staffRole);
        db.UserRoles.Add(new UserRole { UserId = admin.Id, RoleId = adminRole.Id });
        await db.SaveChangesAsync();

        var service = new IdentityManagementService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetUserRolesAsync(admin.Id, new[] { staffRole.Id }));

        Assert.Contains(await db.UserRoles.ToListAsync(), x => x.UserId == admin.Id && x.RoleId == adminRole.Id);
    }

    [Fact]
    public async Task AdminDefaultPermissionsCannotBeChanged()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var adminRole = new Role { Name = "ADMIN" };
        var permission = new Permission { Code = "WAREHOUSE.READ", Name = "Read warehouse" };
        db.AddRange(adminRole, permission);
        await db.SaveChangesAsync();

        var service = new IdentityManagementService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetRolePermissionsAsync(adminRole.Id, new[] { permission.Id }));

        Assert.Empty(await db.RolePermissions.ToListAsync());
    }

    [Fact]
    public async Task RoleAssignmentRejectsInactiveRolesWithoutChangingExistingAssignments()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var user = new User { Username = "staff", Email = "staff@example.test" };
        var currentRole = new Role { Name = "STAFF" };
        var inactiveRole = new Role { Name = "MANAGER", IsActive = false };
        db.AddRange(user, currentRole, inactiveRole);
        db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = currentRole.Id });
        await db.SaveChangesAsync();

        var service = new IdentityManagementService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetUserRolesAsync(user.Id, new[] { inactiveRole.Id }));

        var assignments = await db.UserRoles.Where(x => x.UserId == user.Id).ToListAsync();
        Assert.Single(assignments);
        Assert.Equal(currentRole.Id, assignments[0].RoleId);
    }
}
