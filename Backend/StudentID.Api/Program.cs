using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudentID.Api.Middleware;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Identity;
using StudentID.Infrastructure.Persistence;
using StudentID.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<StudentDbContext>((serviceProvider, options) =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
    var rawConnectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

    var connectionBuilder = new SqliteConnectionStringBuilder(rawConnectionString);
    if (!string.IsNullOrWhiteSpace(connectionBuilder.DataSource)
        && connectionBuilder.DataSource != ":memory:"
        && !Path.IsPathRooted(connectionBuilder.DataSource))
    {
        connectionBuilder.DataSource = Path.GetFullPath(
            Path.Combine(environment.ContentRootPath, connectionBuilder.DataSource));
    }

    var dataDirectory = Path.GetDirectoryName(connectionBuilder.DataSource);
    if (!string.IsNullOrWhiteSpace(dataDirectory) && connectionBuilder.DataSource != ":memory:")
    {
        Directory.CreateDirectory(dataDirectory);
    }

    options.UseSqlite(connectionBuilder.ConnectionString);
});

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<StudentDbContext>()
    .AddDefaultTokenProviders();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "StudentID.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "StudentID.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(Roles.Admin))
    .AddPolicy(Policies.StudentManagement, policy => policy.RequireRole(Roles.Admin, Roles.Registrar))
    .AddPolicy(Policies.CredentialVerification, policy => policy.RequireRole(Roles.Admin, Roles.Verifier));

builder.Services.AddSingleton<LoginRateLimiter>();
builder.Services.AddSingleton<VerificationRateLimiter>();
builder.Services.AddSingleton<IPhotoStorageService, PhotoStorageService>();
builder.Services.AddSingleton<IQrCodeService, QrCodeService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IInstitutionSettingsService, InstitutionSettingsService>();
builder.Services.AddScoped<IAcademicProgramService, AcademicProgramService>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ICredentialService, CredentialService>();
builder.Services.AddScoped<ICredentialCardService, CredentialCardService>();
builder.Services.AddScoped<IVerificationService, VerificationService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IUserManagementService, UserManagementService>();
builder.Services.AddControllers();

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

if (app.Environment.IsDevelopment() && !EF.IsDesignTime)
{
    await IdentitySeeder.SeedDevelopmentAsync(app.Services, app.Configuration, app.Logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(errorApp =>
    {
        errorApp.Run(async context =>
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new ApiErrorResponse("An unexpected error occurred."));
        });
    });
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

app.UseRouting();

if (!string.IsNullOrWhiteSpace(frontendBaseUrl))
{
    app.UseCors("Frontend");
}

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfValidationMiddleware>();

app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok")));
app.MapControllers();

app.Run();

public sealed record HealthResponse(string Status);

public partial class Program;
