using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration;
using UI.SmartCFS.Application.Features.Identity.DTOs;
using UI.SmartCFS.Domain.Entities.Identity;
using UI.SmartCFS.Infrastructure.Features.Identity;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class AuthWorkflowTests
{
    [Fact]
    public async Task PublicRegistrationCreatesCustomerOnlyAndStoresPasswordHash()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customerRole = new Role { Name = "CUSTOMER" };
        var adminRole = new Role { Name = "ADMIN" };
        db.AddRange(customerRole, adminRole);
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = Convert.ToBase64String(new byte[32]),
            ["Jwt:Issuer"] = "UI.SmartCFS.Tests",
            ["Jwt:Audience"] = "UI.SmartCFS.Tests"
        }).Build();

        var service = new AuthService(db, config);
        const string password = "StrongPass123";
        var result = await service.RegisterAsync(new RegisterRequest
        {
            Username = "newcustomer",
            Email = "newcustomer@example.test",
            Password = password,
            FullName = "New Customer"
        });

        var user = await db.Users.SingleAsync(x => x.Id == result.UserId);
        Assert.NotEqual(password, user.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(password, user.PasswordHash));

        var assignedRoles = await db.UserRoles.Where(x => x.UserId == user.Id)
            .Select(x => x.Role.Name).ToListAsync();
        Assert.Equal(new[] { "CUSTOMER" }, assignedRoles);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
    }

    [Fact]
    public async Task InactiveAccountCannotLoginEvenWithCorrectPassword()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var user = new User
        {
            Username = "inactive",
            Email = "inactive@example.test",
            FullName = "Inactive User",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("StrongPass123"),
            IsActive = false
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = Convert.ToBase64String(new byte[32]),
            ["Jwt:Issuer"] = "UI.SmartCFS.Tests",
            ["Jwt:Audience"] = "UI.SmartCFS.Tests"
        }).Build();

        var service = new AuthService(db, config);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.LoginAsync(new LoginRequest
            {
                UsernameOrEmail = user.Username,
                Password = "StrongPass123"
            }));
    }
}
