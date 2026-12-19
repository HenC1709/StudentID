var builder = WebApplication.CreateBuilder(args);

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
