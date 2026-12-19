using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudentID.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

var connectionBuilder = new SqliteConnectionStringBuilder(rawConnectionString);
if (!string.IsNullOrWhiteSpace(connectionBuilder.DataSource)
    && connectionBuilder.DataSource != ":memory:"
    && !Path.IsPathRooted(connectionBuilder.DataSource))
{
    connectionBuilder.DataSource = Path.GetFullPath(
        Path.Combine(builder.Environment.ContentRootPath, connectionBuilder.DataSource));
}

var dataDirectory = Path.GetDirectoryName(connectionBuilder.DataSource);
if (!string.IsNullOrWhiteSpace(dataDirectory) && connectionBuilder.DataSource != ":memory:")
{
    Directory.CreateDirectory(dataDirectory);
}

builder.Services.AddDbContext<StudentDbContext>(options =>
    options.UseSqlite(connectionBuilder.ConnectionString));

var frontendBaseUrl = builder.Configuration["Frontend:BaseUrl"];
if (!string.IsNullOrWhiteSpace(frontendBaseUrl))
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("Frontend", policy =>
            policy.WithOrigins(frontendBaseUrl)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials());
    });
}

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(frontendBaseUrl))
{
    app.UseCors("Frontend");
}

app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok")));

app.Run();

public sealed record HealthResponse(string Status);

public partial class Program;
