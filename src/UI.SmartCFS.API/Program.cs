using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Infrastructure.Persistence;
var builder=WebApplication.CreateBuilder(args);
builder.Services.AddControllers();builder.Services.AddEndpointsApiExplorer();builder.Services.AddSwaggerGen();
builder.Services.AddCors(options=>options.AddPolicy("Frontend",policy=>policy.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()??new[]{"http://localhost:5173","http://127.0.0.1:5173"}).AllowAnyHeader().AllowAnyMethod()));
var connectionString=builder.Configuration.GetConnectionString("DefaultConnection")??throw new InvalidOperationException("Missing ConnectionStrings:DefaultConnection configuration.");
builder.Services.AddDbContext<AppDbContext>(options=>options.UseMySQL(connectionString));
var app=builder.Build();
if(app.Environment.IsDevelopment()){app.UseSwagger();app.UseSwaggerUI();}
app.UseCors("Frontend");if(!app.Environment.IsDevelopment())app.UseHttpsRedirection();app.UseAuthorization();app.MapControllers();app.Run();
