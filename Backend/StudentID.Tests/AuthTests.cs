using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Infrastructure.Identity;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Tests;

public sealed class AuthTests : IDisposable
{
    private const string StrongPassword = "TestPassword#2026";
    private readonly string _databasePath;
    private readonly WebApplicationFactory<Program> _factory;

    public AuthTests()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentid-auth-{Guid.NewGuid():N}.db");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_databasePath}",
                    ["Frontend:BaseUrl"] = "http://localhost:5173",
                    ["RateLimiting:LoginPermitLimit"] = "5",
                    ["RateLimiting:LoginWindowSeconds"] = "60"
                });
            });
        });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        db.Database.Migrate();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!roleManager.RoleExistsAsync(role).GetAwaiter().GetResult())
            {
                roleManager.CreateAsync(new IdentityRole(role)).GetAwaiter().GetResult();
            }
        }
    }

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _databasePath + suffix;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task ProtectedEndpoints_Return401WithoutRedirect_WhenUnauthenticated()
    {
        using var client = CreateClient();

        var meResponse = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meResponse.StatusCode);

        var settingsResponse = await client.GetAsync("/api/institution-settings");
        Assert.Equal(HttpStatusCode.Unauthorized, settingsResponse.StatusCode);

        var logoutResponse = await client.PostAsync("/api/auth/logout", content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, logoutResponse.StatusCode);
    }

    [Fact]
    public async Task Login_WithoutCsrfToken_Returns400()
    {
        await SeedUserAsync("csrf-check@northbridge.edu", "CSRF Admin", Roles.Admin);
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("csrf-check@northbridge.edu", StrongPassword));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_AndLogout_ManageHttpOnlyCookieAndSession()
    {
        await SeedUserAsync("admin@northbridge.edu", "Northbridge Admin", Roles.Admin);
        using var client = CreateClient();

        var csrfToken = await GetCsrfTokenAsync(client);
        using var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("admin@northbridge.edu", StrongPassword))
        };
        loginRequest.Headers.Add("X-CSRF-TOKEN", csrfToken);

        var loginResponse = await client.SendAsync(loginRequest);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var setCookies = loginResponse.Headers.GetValues("Set-Cookie").ToList();
        var authCookie = Assert.Single(setCookies, c => c.StartsWith("StudentID.Auth=", StringComparison.Ordinal));
        Assert.Contains("httponly", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", authCookie, StringComparison.OrdinalIgnoreCase);

        var rawBody = await loginResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", rawBody, StringComparison.OrdinalIgnoreCase);

        var user = await loginResponse.Content.ReadFromJsonAsync<CurrentUserResponse>();
        Assert.NotNull(user);
        Assert.Equal("admin@northbridge.edu", user.Email);
        Assert.Equal("Northbridge Admin", user.FullName);
        Assert.Equal(Roles.Admin, user.Role);

        // Authenticated /api/auth/me succeeds
        var meResponse = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        // Logout without CSRF token is rejected with 400
        var logoutWithoutCsrf = await client.PostAsync("/api/auth/logout", content: null);
        Assert.Equal(HttpStatusCode.BadRequest, logoutWithoutCsrf.StatusCode);

        // Refresh CSRF token for authenticated principal and log out
        var authCsrf = await GetCsrfTokenAsync(client);
        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutRequest.Headers.Add("X-CSRF-TOKEN", authCsrf);
        var logoutResponse = await client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        // Subsequent /api/auth/me returns 401
        var afterLogoutMe = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogoutMe.StatusCode);
    }

    [Fact]
    public async Task Login_WithInvalidPasswordUnknownUserOrInactiveAccount_ReturnsGeneric401()
    {
        await SeedUserAsync("active@northbridge.edu", "Active User", Roles.Registrar, isActive: true);
        await SeedUserAsync("inactive@northbridge.edu", "Inactive User", Roles.Registrar, isActive: false);

        using var client = CreateClient();
        var csrfToken = await GetCsrfTokenAsync(client);

        var cases = new[]
        {
            new LoginRequest("unknown@northbridge.edu", StrongPassword),
            new LoginRequest("active@northbridge.edu", "WrongPassword#2026"),
            new LoginRequest("inactive@northbridge.edu", StrongPassword)
        };

        var messages = new List<string>();
        foreach (var payload in cases)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(payload)
            };
            req.Headers.Add("X-CSRF-TOKEN", csrfToken);

            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            var err = await resp.Content.ReadFromJsonAsync<ApiErrorResponse>();
            Assert.NotNull(err);
            messages.Add(err.Error);
        }

        Assert.Single(messages.Distinct());
    }

    [Fact]
    public async Task DeactivatedUser_ExistingSession_Returns401OnMe()
    {
        var userId = await SeedUserAsync("revoked-staff@northbridge.edu", "Staff User", Roles.Registrar);
        using var client = CreateClient();
        await SignInAsync(client, "revoked-staff@northbridge.edu", StrongPassword);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByIdAsync(userId);
            Assert.NotNull(user);
            user.IsActive = false;
            await userManager.UpdateAsync(user);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task AdminOnlyEndpoint_Returns200ForAdmin_And403ForRegistrarAndVerifier()
    {
        await SeedUserAsync("admin-role@northbridge.edu", "Admin User", Roles.Admin);
        await SeedUserAsync("registrar-role@northbridge.edu", "Registrar User", Roles.Registrar);
        await SeedUserAsync("verifier-role@northbridge.edu", "Verifier User", Roles.Verifier);

        using var adminClient = CreateClient();
        await SignInAsync(adminClient, "admin-role@northbridge.edu", StrongPassword);
        var adminResp = await adminClient.GetAsync("/api/institution-settings");
        Assert.Equal(HttpStatusCode.OK, adminResp.StatusCode);
        var dto = await adminResp.Content.ReadFromJsonAsync<InstitutionSettingsDto>();
        Assert.NotNull(dto);
        Assert.Equal("Northbridge Institute", dto.InstitutionName);

        using var registrarClient = CreateClient();
        await SignInAsync(registrarClient, "registrar-role@northbridge.edu", StrongPassword);
        var registrarResp = await registrarClient.GetAsync("/api/institution-settings");
        Assert.Equal(HttpStatusCode.Forbidden, registrarResp.StatusCode);

        using var verifierClient = CreateClient();
        await SignInAsync(verifierClient, "verifier-role@northbridge.edu", StrongPassword);
        var verifierResp = await verifierClient.GetAsync("/api/institution-settings");
        Assert.Equal(HttpStatusCode.Forbidden, verifierResp.StatusCode);
    }

    [Fact]
    public async Task AuthorizationPolicies_EnforceD001AndRoleMatrix()
    {
        using var scope = _factory.Services.CreateScope();
        var authz = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        var admin = CreatePrincipal(Roles.Admin);
        var registrar = CreatePrincipal(Roles.Registrar);
        var verifier = CreatePrincipal(Roles.Verifier);

        // D-001: CredentialVerification allows Verifier and Admin only, never Registrar
        Assert.True((await authz.AuthorizeAsync(admin, Policies.CredentialVerification)).Succeeded);
        Assert.True((await authz.AuthorizeAsync(verifier, Policies.CredentialVerification)).Succeeded);
        Assert.False((await authz.AuthorizeAsync(registrar, Policies.CredentialVerification)).Succeeded);

        // StudentManagement allows Admin and Registrar, never Verifier
        Assert.True((await authz.AuthorizeAsync(admin, Policies.StudentManagement)).Succeeded);
        Assert.True((await authz.AuthorizeAsync(registrar, Policies.StudentManagement)).Succeeded);
        Assert.False((await authz.AuthorizeAsync(verifier, Policies.StudentManagement)).Succeeded);

        // AdminOnly allows Admin only
        Assert.True((await authz.AuthorizeAsync(admin, Policies.AdminOnly)).Succeeded);
        Assert.False((await authz.AuthorizeAsync(registrar, Policies.AdminOnly)).Succeeded);
        Assert.False((await authz.AuthorizeAsync(verifier, Policies.AdminOnly)).Succeeded);
    }

    [Fact]
    public async Task Login_RateLimit_BlocksSixthAttemptPerIpAndEmail()
    {
        await SeedUserAsync("ratelimit-a@northbridge.edu", "User A", Roles.Verifier);
        await SeedUserAsync("ratelimit-b@northbridge.edu", "User B", Roles.Verifier);

        using var client = CreateClient();
        var csrfToken = await GetCsrfTokenAsync(client);

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new LoginRequest("ratelimit-a@northbridge.edu", "BadPass#2026"))
            };
            req.Headers.Add("X-CSRF-TOKEN", csrfToken);
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        // 6th attempt for same IP + email returns 429 TooManyRequests with Retry-After
        using (var sixth = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("ratelimit-a@northbridge.edu", StrongPassword))
        })
        {
            sixth.Headers.Add("X-CSRF-TOKEN", csrfToken);
            var resp = await client.SendAsync(sixth);
            Assert.Equal(HttpStatusCode.TooManyRequests, resp.StatusCode);
            Assert.True(resp.Headers.Contains("Retry-After"));
        }

        // Different email from same IP is tracked in its own partition and still allowed
        using var otherEmailReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("ratelimit-b@northbridge.edu", StrongPassword))
        };
        otherEmailReq.Headers.Add("X-CSRF-TOKEN", csrfToken);
        var otherResp = await client.SendAsync(otherEmailReq);
        Assert.Equal(HttpStatusCode.OK, otherResp.StatusCode);
    }

    [Fact]
    public async Task IdentitySeeder_BootstrapsRolesAndInitialAdminIdempotently_WithoutLeakingPassword()
    {
        const string bootstrapPassword = "BootstrapSecret#2026!";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["BootstrapAdmin:Email"] = "bootstrap-admin@northbridge.edu",
                ["BootstrapAdmin:Password"] = bootstrapPassword,
                ["BootstrapAdmin:FullName"] = "Initial Admin"
            })
            .Build();

        await IdentitySeeder.SeedDevelopmentAsync(_factory.Services, config, NullLogger.Instance);
        // Running a second time must be idempotent
        await IdentitySeeder.SeedDevelopmentAsync(_factory.Services, config, NullLogger.Instance);

        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();

        var admins = await userManager.GetUsersInRoleAsync(Roles.Admin);
        var admin = Assert.Single(admins);
        Assert.Equal("bootstrap-admin@northbridge.edu", admin.Email);
        Assert.Equal("Initial Admin", admin.FullName);
        Assert.True(admin.IsActive);

        var logs = await db.AuditLogs.AsNoTracking().ToListAsync();
        Assert.Contains(logs, l => l.Action == "UserCreated" && l.EntityType == "User");
        Assert.Contains(logs, l => l.Action == "RoleAssigned" && l.EntityType == "User");
        Assert.DoesNotContain(logs, l => (l.NewValues ?? string.Empty).Contains(bootstrapPassword, StringComparison.Ordinal));
    }

    private HttpClient CreateClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    private async Task<string> SeedUserAsync(string email, string fullName, string role, bool isActive = true)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            EmailConfirmed = true,
            IsActive = isActive,
            CreatedAt = DateTime.UtcNow
        };

        var created = await userManager.CreateAsync(user, StrongPassword);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(e => e.Description)));

        var addedRole = await userManager.AddToRoleAsync(user, role);
        Assert.True(addedRole.Succeeded, string.Join("; ", addedRole.Errors.Select(e => e.Description)));

        return user.Id;
    }

    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        var csrfResponse = await client.GetAsync("/api/auth/csrf");
        csrfResponse.EnsureSuccessStatusCode();
        var payload = await csrfResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        Assert.NotNull(payload);
        Assert.False(string.IsNullOrWhiteSpace(payload.Token));
        return payload.Token;
    }

    private static async Task SignInAsync(HttpClient client, string email, string password)
    {
        var csrfToken = await GetCsrfTokenAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, password))
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);

        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static ClaimsPrincipal CreatePrincipal(string role) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, role)
        ], authenticationType: "TestAuth"));
}
