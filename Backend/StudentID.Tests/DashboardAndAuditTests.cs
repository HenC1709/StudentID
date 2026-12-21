using System.Net;
using System.Net.Http.Json;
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

public sealed class DashboardAndAuditTests : IDisposable
{
    private const string StrongPassword = "TestPassword#2026";
    private readonly string _databasePath;
    private readonly WebApplicationFactory<Program> _factory;

    public DashboardAndAuditTests()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentid-dash-audit-{Guid.NewGuid():N}.db");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_databasePath}",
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
    }

    [Fact]
    public async Task Dashboard_CountsOnlyCurrentCredentialsPerStudent_AndEnforcesAuth()
    {
        await SeedUserAsync("admin-d@northbridge.edu", "Ada Admin", Roles.Admin);
        await SeedUserAsync("reg-d@northbridge.edu", "Rosa Registrar", Roles.Registrar);
        await SeedUserAsync("ver-d@northbridge.edu", "Valeria Verifier", Roles.Verifier);

        using var anonClient = CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/dashboard")).StatusCode);

        using var verClient = CreateClient();
        await SignInAndGetCsrfAsync(verClient, "ver-d@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await verClient.GetAsync("/api/dashboard")).StatusCode);

        using var adminClient = CreateClient();
        var adminCsrf = await SignInAndGetCsrfAsync(adminClient, "admin-d@northbridge.edu");

        var csProg = await CreateProgramViaApiAsync(adminClient, adminCsrf, "CS-700", "Computer Science");
        var artProg = await CreateProgramViaApiAsync(adminClient, adminCsrf, "ART-700", "Fine Arts");

        var s1 = await CreateStudentViaApiAsync(adminClient, adminCsrf, "Alice", "Active", "DOC-D1", csProg.Id);
        var s2 = await CreateStudentViaApiAsync(adminClient, adminCsrf, "Bob", "Expired", "DOC-D2", csProg.Id);
        var s3 = await CreateStudentViaApiAsync(adminClient, adminCsrf, "Cara", "Suspended", "DOC-D3", csProg.Id);
        var s4 = await CreateStudentViaApiAsync(adminClient, adminCsrf, "Dan", "Revoked", "DOC-D4", artProg.Id);

        // S1: issue then renew => 1 Superseded (historical) + 1 Active (current)
        var c1 = await IssueCredentialViaApiAsync(adminClient, adminCsrf, s1.Id);
        var c1Renewed = await PostEmptyWithCsrfAsync(adminClient, $"/api/credentials/{c1.Id}/renew", adminCsrf);
        Assert.Equal(HttpStatusCode.Created, c1Renewed.StatusCode);

        // S2: issue then expire in DB (derived Expired)
        var c2 = await IssueCredentialViaApiAsync(adminClient, adminCsrf, s2.Id);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
            var entity = await db.Credentials.SingleAsync(c => c.Id == c2.Id);
            entity.IssuedAt = DateTime.UtcNow.AddYears(-2);
            entity.ExpiresAt = DateTime.UtcNow.AddDays(-2);
            await db.SaveChangesAsync();
        }

        // S3: issue then suspend
        var c3 = await IssueCredentialViaApiAsync(adminClient, adminCsrf, s3.Id);
        Assert.Equal(HttpStatusCode.OK, (await PostEmptyWithCsrfAsync(adminClient, $"/api/credentials/{c3.Id}/suspend", adminCsrf)).StatusCode);

        // S4: issue then revoke (historical only)
        var c4 = await IssueCredentialViaApiAsync(adminClient, adminCsrf, s4.Id);
        Assert.Equal(HttpStatusCode.OK, (await PostEmptyWithCsrfAsync(adminClient, $"/api/credentials/{c4.Id}/revoke", adminCsrf)).StatusCode);

        // Trigger a CredentialVerified audit record; must NOT appear in Dashboard recent credential activity
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync($"/api/verify/by-number/{c1.CredentialNumber}")).StatusCode);

        // Registrar and Admin both get real SQLite counts per D-013
        using var regClient = CreateClient();
        await SignInAndGetCsrfAsync(regClient, "reg-d@northbridge.edu");
        var summary = await regClient.GetFromJsonAsync<DashboardSummaryDto>("/api/dashboard");
        Assert.NotNull(summary);
        Assert.Equal(4, summary.TotalStudents);
        Assert.Equal(4, summary.ActiveStudents);
        Assert.Equal(1, summary.ActiveCredentials);
        Assert.Equal(1, summary.ExpiredCredentials);
        Assert.Equal(1, summary.SuspendedCredentials);
        Assert.Equal(4, summary.RecentStudents.Count);
        Assert.DoesNotContain(summary.RecentCredentialActivity, a => a.Action == "CredentialVerified");
        Assert.Contains(summary.RecentCredentialActivity, a => a.Action == "CredentialRenewed");

        Assert.Equal(2, summary.ProgramDistribution.Count);
        Assert.Equal("CS-700", summary.ProgramDistribution[0].ProgramCode);
        Assert.Equal(3, summary.ProgramDistribution[0].StudentCount);
        Assert.Equal("ART-700", summary.ProgramDistribution[1].ProgramCode);
        Assert.Equal(1, summary.ProgramDistribution[1].StudentCount);
    }

    [Fact]
    public async Task Audit_AdminSeesAll_RegistrarStrictlyFilteredPerD009_VerifierDenied403()
    {
        var adminId = await SeedUserAsync("admin-a@northbridge.edu", "Ada Admin", Roles.Admin);
        await SeedUserAsync("reg-a@northbridge.edu", "Rosa Registrar", Roles.Registrar);
        await SeedUserAsync("ver-a@northbridge.edu", "Valeria Verifier", Roles.Verifier);

        using var adminClient = CreateClient();
        var adminCsrf = await SignInAndGetCsrfAsync(adminClient, "admin-a@northbridge.edu");

        var prog = await CreateProgramViaApiAsync(adminClient, adminCsrf, "ENG-701", "Engineering");
        var student = await CreateStudentViaApiAsync(adminClient, adminCsrf, "Grace", "Hopper", "DOC-A1", prog.Id);
        var cred = await IssueCredentialViaApiAsync(adminClient, adminCsrf, student.Id);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync($"/api/verify/by-number/{cred.CredentialNumber}")).StatusCode);

        // Seed UserCreated + RoleAssigned audit entries directly
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
            db.AuditLogs.AddRange(
                new AuditLog { Id = Guid.NewGuid(), ActorUserId = adminId, Action = "UserCreated", EntityType = "User", Timestamp = DateTime.UtcNow },
                new AuditLog { Id = Guid.NewGuid(), ActorUserId = adminId, Action = "RoleAssigned", EntityType = "User", Timestamp = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        // Anonymous => 401; Verifier => 403
        using var anonClient = CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/audit")).StatusCode);

        using var verClient = CreateClient();
        await SignInAndGetCsrfAsync(verClient, "ver-a@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await verClient.GetAsync("/api/audit")).StatusCode);

        // Admin sees all 6 events and can filter by action, entityType, actor, and paginate
        var adminAll = await adminClient.GetFromJsonAsync<PagedResponse<AuditLogItemDto>>("/api/audit?pageSize=25");
        Assert.Equal(6, adminAll!.TotalCount);
        Assert.Contains(adminAll.Items, i => i.Action == "CredentialVerified");
        Assert.Contains(adminAll.Items, i => i.EntityType == "User");
        Assert.Contains(adminAll.Items, i => i.EntityType == "AcademicProgram");

        var adminVerifyOnly = await adminClient.GetFromJsonAsync<PagedResponse<AuditLogItemDto>>("/api/audit?action=CredentialVerified");
        Assert.Single(adminVerifyOnly!.Items);

        var adminByActor = await adminClient.GetFromJsonAsync<PagedResponse<AuditLogItemDto>>("/api/audit?actor=admin-a@northbridge.edu&page=1&pageSize=2");
        Assert.Equal(6, adminByActor!.TotalCount);
        Assert.Equal(3, adminByActor.TotalPages);
        Assert.Equal(2, adminByActor.Items.Count);

        // Registrar sees ONLY StudentCreated and CredentialIssued (2 items), NEVER CredentialVerified, User, or AcademicProgram (D-009)
        using var regClient = CreateClient();
        await SignInAndGetCsrfAsync(regClient, "reg-a@northbridge.edu");

        var regAll = await regClient.GetFromJsonAsync<PagedResponse<AuditLogItemDto>>("/api/audit?pageSize=25");
        Assert.Equal(2, regAll!.TotalCount);
        Assert.All(regAll.Items, item =>
        {
            Assert.True(item.EntityType is "Student" or "Credential");
            Assert.NotEqual("CredentialVerified", item.Action);
        });

        // Even explicit query-parameter probing by Registrar returns 0 forbidden records
        Assert.Empty((await regClient.GetFromJsonAsync<PagedResponse<AuditLogItemDto>>("/api/audit?action=CredentialVerified"))!.Items);
        Assert.Empty((await regClient.GetFromJsonAsync<PagedResponse<AuditLogItemDto>>("/api/audit?entityType=User"))!.Items);
        Assert.Empty((await regClient.GetFromJsonAsync<PagedResponse<AuditLogItemDto>>("/api/audit?entityType=AcademicProgram"))!.Items);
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

    private static async Task<AcademicProgramDto> CreateProgramViaApiAsync(HttpClient client, string csrf, string code, string name)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/programs")
        {
            Content = JsonContent.Create(new CreateAcademicProgramRequest(code, name))
        };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AcademicProgramDto>())!;
    }

    private static async Task<StudentDetailDto> CreateStudentViaApiAsync(
        HttpClient client, string csrf, string first, string last, string doc, Guid programId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/students")
        {
            Content = JsonContent.Create(new CreateStudentRequest(
                first, last, doc, $"{doc.ToLowerInvariant()}@northbridge.edu", null, programId, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)))
        };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<StudentDetailDto>())!;
    }

    private static async Task<CredentialDto> IssueCredentialViaApiAsync(HttpClient client, string csrf, Guid studentId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/credentials")
        {
            Content = JsonContent.Create(new IssueCredentialRequest(studentId))
        };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<CredentialDto>())!;
    }

    private static async Task<HttpResponseMessage> PostEmptyWithCsrfAsync(HttpClient client, string url, string csrf)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(req);
    }
}
