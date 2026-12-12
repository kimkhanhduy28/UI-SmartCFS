using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using UI.SmartCFS.Application.Features.Identity.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Identity;
using UI.SmartCFS.Application.Features.MasterData.Interfaces;
using UI.SmartCFS.Infrastructure.Features.MasterData;
using UI.SmartCFS.Application.Features.Inbound.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Inbound;
using UI.SmartCFS.Application.Features.Inventory.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Inventory;
using UI.SmartCFS.Application.Features.Inspection.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Inspection;
using UI.SmartCFS.Application.Features.Outbound.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Outbound;
using UI.SmartCFS.Application.Features.Documents.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Documents;
using UI.SmartCFS.Application.Features.Billing.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Billing;
using UI.SmartCFS.Application.Features.AI.Interfaces;
using UI.SmartCFS.Infrastructure.Features.AI;
using UI.SmartCFS.Infrastructure.Persistence;
using UI.SmartCFS.API.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173", "http://127.0.0.1:5173" };
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString) && builder.Environment.IsEnvironment("Testing"))
    connectionString = "Server=localhost;Database=unused;User=root;Password=unused;";
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Thiếu ConnectionStrings:DefaultConnection.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySQL(connectionString));

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IIdentityManagementService, IdentityManagementService>();
builder.Services.AddScoped<IMasterDataService, MasterDataService>();
builder.Services.AddScoped<IInboundService, InboundService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IInventoryCountService, InventoryCountService>();
builder.Services.AddScoped<IInspectionService, InspectionService>();
builder.Services.AddScoped<IOutboundService, OutboundService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddSingleton<IDocumentFileStorage, LocalDocumentFileStorage>();
builder.Services.AddHttpClient("DocumentOcr", client =>
{
    client.Timeout = TimeSpan.FromMinutes(3);
});
builder.Services.AddScoped<IBillingService, BillingService>();
builder.Services.AddScoped<IAIService, AIService>();
builder.Services.AddHttpClient<IOllamaInferenceProvider, OllamaInferenceProvider>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(5);
});
builder.Services.AddHttpClient<IOpenAIInferenceProvider, OpenAIInferenceProvider>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(5);
});
builder.Services.AddScoped<IAIInferenceService, AIInferenceService>();

var jwtKey = builder.Configuration["Jwt:Key"];
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];
if (builder.Environment.IsEnvironment("Testing"))
{
    jwtKey ??= Convert.ToBase64String(Enumerable.Range(1, 32).Select(x => (byte)x).ToArray());
    jwtIssuer ??= "UI.SmartCFS.Tests";
    jwtAudience ??= "UI.SmartCFS.Tests";
}
if (string.IsNullOrWhiteSpace(jwtKey))
    throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");
if (string.IsNullOrWhiteSpace(jwtIssuer))
    throw new InvalidOperationException("Thiếu cấu hình Jwt:Issuer.");
if (string.IsNullOrWhiteSpace(jwtAudience))
    throw new InvalidOperationException("Thiếu cấu hình Jwt:Audience.");

byte[] jwtKeyBytes;
try
{
    jwtKeyBytes = Convert.FromBase64String(jwtKey);
}
catch (FormatException)
{
    throw new InvalidOperationException("Jwt:Key phải là chuỗi Base64 hợp lệ.");
}

if (jwtKeyBytes.Length < 32)
    throw new InvalidOperationException("Jwt:Key phải có ít nhất 256 bit.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtKeyBytes),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = System.Security.Claims.ClaimTypes.Name,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Local Vite development uses HTTP; redirecting its CORS preflight to HTTPS
// fails when no HTTPS endpoint is configured in launchSettings.json.
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// CORS must run before authentication and handle browser preflight requests.
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<AuditLogMiddleware>();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "UI.SmartCFS.API" }));
app.MapControllers();

if (!app.Environment.IsEnvironment("Testing"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
    await IdentityDataSeeder.SeedAsync(dbContext, scope.ServiceProvider.GetRequiredService<IConfiguration>());
}

app.Run();

public partial class Program { }
