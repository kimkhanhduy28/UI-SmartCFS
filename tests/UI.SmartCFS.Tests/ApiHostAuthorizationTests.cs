using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class ApiHostAuthorizationTests : IClassFixture<ApiHostFactory>
{
    private readonly HttpClient _client;
    public ApiHostAuthorizationTests(ApiHostFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task OperationalEndpointRejectsAnonymousRequests()
    {
        var response = await _client.GetAsync("/api/inventory/balances");
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OperationalEndpointRejectsCustomerRole()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/inventory/balances");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", ApiHostFactory.CreateToken("CUSTOMER"));
        var response = await _client.SendAsync(request);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task OperationalRoleCanReachInventoryController()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "/api/inventory/movements?from=2026-12-12&to=2026-12-11");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", ApiHostFactory.CreateToken("STAFF"));
        var response = await _client.SendAsync(request);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task NonAdminCannotReachAuditEndpoint()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/audit/logs");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", ApiHostFactory.CreateToken("MANAGER"));
        var response = await _client.SendAsync(request);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
    }
}

public sealed class ApiHostFactory : WebApplicationFactory<Program>
{
    private const string Issuer = "UI.SmartCFS.Tests";
    private const string Audience = "UI.SmartCFS.Tests";
    private static readonly byte[] Key = Enumerable.Range(1, 32).Select(x => (byte)x).ToArray();

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=unused;User=root;Password=unused;",
                ["Jwt:Key"] = Convert.ToBase64String(Key),
                ["Jwt:Issuer"] = Issuer,
                ["Jwt:Audience"] = Audience
            });
        });
    }

    public static string CreateToken(string role)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Key), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(Issuer, Audience,
            new[] { new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim(ClaimTypes.Role, role) },
            expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
