using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Entities;
using StudentID.Infrastructure.Identity;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Tests;

public sealed class UserAndSettingsTests : IDisposable
{
    private const string StrongPassword = "TestPassword#2026";
    private static readonly byte[] ValidOneByOnePng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNgYGAAAAAEAAH2FzhVAAAAAElFTkSuQmCC");

    private readonly string _databasePath;
    private readonly string _photosPath;
    private readonly WebApplicationFactory<Program> _factory;

    public UserAndSettingsTests()
    {
        var runId = Guid.NewGuid().ToString("N");
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentid-users-settings-{runId}.db");
        _photosPath = Path.Combine(Path.GetTempPath(), $"studentid-users-photos-{runId}");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_databasePath}",
                    ["Storage:PhotosPath"] = _photosPath,
                    ["Frontend:BaseUrl"] = "http://localhost:5173"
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

        if (Directory.Exists(_photosPath))
        {
            Directory.Delete(_photosPath, recursive: true);
        }
    }

    [Fact]
    public async Task Users_AdminManagesAccountsAndRoles_ProtectsSelfAndLastAdmin_NonAdminsDenied()
    {
        var adminId = await SeedUserAsync("admin-u7@northbridge.edu", "Ada Admin", Roles.Admin);
        await SeedUserAsync("reg-u7@northbridge.edu", "Rosa Registrar", Roles.Registrar);
        await SeedUserAsync("ver-u7@northbridge.edu", "Valeria Verifier", Roles.Verifier);

        // Anonymous => 401; Registrar & Verifier => 403
        using var anonClient = CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/users")).StatusCode);

        using var regClient = CreateClient();
        await SignInAndGetCsrfAsync(regClient, "reg-u7@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await regClient.GetAsync("/api/users")).StatusCode);

        using var verClient = CreateClient();
        await SignInAndGetCsrfAsync(verClient, "ver-u7@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await verClient.GetAsync("/api/users")).StatusCode);

        // Admin lists & creates a new user
        using var adminClient = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(adminClient, "admin-u7@northbridge.edu");

        const string newPassword = "StaffSecret#2026";
        var createResp = await PostJsonWithCsrfAsync(
            adminClient,
            "/api/users",
            new CreateUserRequest("newstaff@northbridge.edu", "New Staff", newPassword, Roles.Registrar),
            csrf);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var rawBody = await createResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(newPassword, rawBody, StringComparison.Ordinal);

        var created = (await createResp.Content.ReadFromJsonAsync<UserListItemDto>())!;
        Assert.Equal("newstaff@northbridge.edu", created.Email);
        Assert.Equal(Roles.Registrar, created.Role);
        Assert.True(created.IsActive);

        // Duplicate email => 409; invalid role => 400
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await PostJsonWithCsrfAsync(adminClient, "/api/users", new CreateUserRequest("newstaff@northbridge.edu", "Dup", newPassword, Roles.Registrar), csrf)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostJsonWithCsrfAsync(adminClient, "/api/users", new CreateUserRequest("badrole@northbridge.edu", "Bad", newPassword, "SuperHero"), csrf)).StatusCode);

        // Admin updates role Registrar -> Verifier
        var roleResp = await PutJsonWithCsrfAsync(adminClient, $"/api/users/{created.Id}/role", new UpdateUserRoleRequest(Roles.Verifier), csrf);
        Assert.Equal(HttpStatusCode.OK, roleResp.StatusCode);
        Assert.Equal(Roles.Verifier, (await roleResp.Content.ReadFromJsonAsync<UserListItemDto>())!.Role);

        // Active session for the newly created user works before deactivation
        using var staffClient = CreateClient();
        var staffAnonCsrf = (await staffClient.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf"))!.Token;
        using (var staffLogin = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("newstaff@northbridge.edu", newPassword))
        })
        {
            staffLogin.Headers.Add("X-CSRF-TOKEN", staffAnonCsrf);
            Assert.Equal(HttpStatusCode.OK, (await staffClient.SendAsync(staffLogin)).StatusCode);
        }

        var meBeforeDeactivation = await staffClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meBeforeDeactivation.StatusCode);
        Assert.Equal("nosniff", meBeforeDeactivation.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", meBeforeDeactivation.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", meBeforeDeactivation.Headers.GetValues("Referrer-Policy").Single());

        // Admin deactivates the user => existing session is immediately invalidated AND new logins fail (401)
        var deactResp = await PutJsonWithCsrfAsync(adminClient, $"/api/users/{created.Id}/status", new UpdateUserStatusRequest(false), csrf);
        Assert.Equal(HttpStatusCode.OK, deactResp.StatusCode);
        Assert.False((await deactResp.Content.ReadFromJsonAsync<UserListItemDto>())!.IsActive);

        Assert.Equal(HttpStatusCode.Unauthorized, (await staffClient.GetAsync("/api/auth/me")).StatusCode);

        using var deactivatedLoginClient = CreateClient();
        var anonCsrf = (await deactivatedLoginClient.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf"))!.Token;
        using var loginReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("newstaff@northbridge.edu", newPassword))
        };
        loginReq.Headers.Add("X-CSRF-TOKEN", anonCsrf);
        Assert.Equal(HttpStatusCode.Unauthorized, (await deactivatedLoginClient.SendAsync(loginReq)).StatusCode);

        // Admin cannot self-demote or self-deactivate (409)
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await PutJsonWithCsrfAsync(adminClient, $"/api/users/{adminId}/role", new UpdateUserRoleRequest(Roles.Registrar), csrf)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await PutJsonWithCsrfAsync(adminClient, $"/api/users/{adminId}/status", new UpdateUserStatusRequest(false), csrf)).StatusCode);

        // Audit logs recorded UserCreated, RoleAssigned, UserUpdated without password
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        var logs = await db.AuditLogs.AsNoTracking().Where(a => a.EntityType == "User").ToListAsync();
        Assert.Contains(logs, l => l.Action == "UserCreated");
        Assert.Contains(logs, l => l.Action == "RoleAssigned");
        Assert.Contains(logs, l => l.Action == "UserUpdated");
        Assert.DoesNotContain(logs, l => (l.NewValues ?? string.Empty).Contains(newPassword, StringComparison.Ordinal));
    }

    [Fact]
    public async Task InstitutionSettings_AdminUpdatesAndUploadsLogo_ReflectedInCardAndPdf()
    {
        await SeedUserAsync("admin-s7@northbridge.edu", "Ada Admin", Roles.Admin);
        await SeedUserAsync("reg-s7@northbridge.edu", "Rosa Registrar", Roles.Registrar);

        using var regClient = CreateClient();
        var regCsrf = await SignInAndGetCsrfAsync(regClient, "reg-s7@northbridge.edu");

        // Registrar cannot edit settings or upload logo (403)
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await PutJsonWithCsrfAsync(
                regClient,
                "/api/institution-settings",
                new UpdateInstitutionSettingsRequest("Hacked", "Hacked", 12),
                regCsrf)).StatusCode);

        using var adminClient = CreateClient();
        var adminCsrf = await SignInAndGetCsrfAsync(adminClient, "admin-s7@northbridge.edu");

        // Update settings
        var updateResp = await PutJsonWithCsrfAsync(
            adminClient,
            "/api/institution-settings",
            new UpdateInstitutionSettingsRequest(
                "Northbridge Technical University",
                "Authorized staff must sign in at StudentID before validating credentials.",
                24),
            adminCsrf);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = (await updateResp.Content.ReadFromJsonAsync<InstitutionSettingsDto>())!;
        Assert.Equal("Northbridge Technical University", updated.InstitutionName);
        Assert.Equal(24, updated.DefaultCredentialValidityMonths);

        // Spoofed logo rejected with 400
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await UploadLogoAsync(adminClient, "fake.png", "image/png", "not-png"u8.ToArray(), adminCsrf)).StatusCode);

        // Valid PNG logo succeeds
        var logoResp = await UploadLogoAsync(adminClient, "crest.png", "image/png", ValidOneByOnePng, adminCsrf);
        Assert.Equal(HttpStatusCode.OK, logoResp.StatusCode);
        var withLogo = (await logoResp.Content.ReadFromJsonAsync<InstitutionSettingsDto>())!;
        Assert.True(withLogo.HasLogo);
        Assert.Equal("/api/institution-settings/logo", withLogo.LogoUrl);

        // Authenticated Registrar can fetch logo (for ID Card Studio), anonymous gets 401
        var getLogoReg = await regClient.GetAsync(withLogo.LogoUrl);
        Assert.Equal(HttpStatusCode.OK, getLogoReg.StatusCode);
        Assert.Equal("image/png", getLogoReg.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", getLogoReg.Headers.GetValues("X-Content-Type-Options").Single());

        using var anonClient = CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync(withLogo.LogoUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/institution-settings/branding")).StatusCode);

        // Any authenticated role can fetch branding for sidebar/header live feedback
        var branding = await regClient.GetFromJsonAsync<InstitutionBrandingDto>("/api/institution-settings/branding");
        Assert.NotNull(branding);
        Assert.Equal("Northbridge Technical University", branding.InstitutionName);
        Assert.True(branding.HasLogo);
        Assert.Equal("/api/institution-settings/logo", branding.LogoUrl);

        // Seed program + student + credential and verify card preview & CR80 PDF use updated institution + logo
        var progResp = await PostJsonWithCsrfAsync(adminClient, "/api/programs", new CreateAcademicProgramRequest("CS-7B", "CS"), adminCsrf);
        var prog = (await progResp.Content.ReadFromJsonAsync<AcademicProgramDto>())!;
        var stuResp = await PostJsonWithCsrfAsync(
            adminClient,
            "/api/students",
            new CreateStudentRequest("Ada", "Lovelace", "DOC-7B1", "ada7b@nb.edu", null, prog.Id, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)),
            adminCsrf);
        var stu = (await stuResp.Content.ReadFromJsonAsync<StudentDetailDto>())!;
        var credResp = await PostJsonWithCsrfAsync(adminClient, "/api/credentials", new IssueCredentialRequest(stu.Id), adminCsrf);
        var cred = (await credResp.Content.ReadFromJsonAsync<CredentialDto>())!;

        var card = await regClient.GetFromJsonAsync<CredentialCardDto>($"/api/credentials/{cred.Id}/card");
        Assert.True(card!.HasInstitutionLogo);
        Assert.Equal("/api/institution-settings/logo", card.InstitutionLogoUrl);
        Assert.Equal("Northbridge Technical University", card.InstitutionName);

        var pdfResp = await regClient.GetAsync($"/api/credentials/{cred.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF-", Encoding.Latin1.GetString(pdfBytes));
    }

    private HttpClient CreateClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    private async Task<string> SeedUserAsync(string email, string fullName, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        Assert.True((await userManager.CreateAsync(user, StrongPassword)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded);
        return user.Id;
    }

    private static async Task<string> SignInAndGetCsrfAsync(HttpClient client, string email)
    {
        var anonCsrf = (await client.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf"))!.Token;
        using var loginReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, StrongPassword))
        };
        loginReq.Headers.Add("X-CSRF-TOKEN", anonCsrf);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(loginReq)).StatusCode);

        return (await client.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf"))!.Token;
    }

    private static async Task<HttpResponseMessage> PostJsonWithCsrfAsync<T>(HttpClient client, string url, T payload, string csrf)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(payload) };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(req);
    }

    private static async Task<HttpResponseMessage> PutJsonWithCsrfAsync<T>(HttpClient client, string url, T payload, string csrf)
    {
        using var req = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(payload) };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(req);
    }

    private static async Task<HttpResponseMessage> UploadLogoAsync(
        HttpClient client, string fileName, string mediaType, byte[] bytes, string csrf)
    {
        using var content = new MultipartFormDataContent();
        using var byteContent = new ByteArrayContent(bytes);
        byteContent.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        content.Add(byteContent, "file", fileName);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/institution-settings/logo") { Content = content };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(req);
    }
}
