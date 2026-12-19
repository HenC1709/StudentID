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
using StudentID.Core.Enums;
using StudentID.Infrastructure.Identity;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Tests;

public sealed class CredentialTests : IDisposable
{
    private const string StrongPassword = "TestPassword#2026";
    private readonly string _databasePath;
    private readonly WebApplicationFactory<Program> _factory;

    public CredentialTests()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentid-creds-{Guid.NewGuid():N}.db");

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
    public async Task Issue_GeneratesSequentialNumberAndUniqueOpaqueToken_AndAuditsWithoutToken()
    {
        await SeedUserAsync("reg-issue@northbridge.edu", Roles.Registrar);
        var programId = await SeedProgramAsync("CS-401", "Computer Science");
        var student1 = await SeedStudentAsync(programId, "STU-2026-0001", "DOC-C101", isActive: true);
        var student2 = await SeedStudentAsync(programId, "STU-2026-0002", "DOC-C102", isActive: true);

        using var client = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(client, "reg-issue@northbridge.edu");
        var year = DateTime.UtcNow.Year;

        var resp1 = await PostJsonWithCsrfAsync(client, "/api/credentials", new IssueCredentialRequest(student1), csrf);
        Assert.Equal(HttpStatusCode.Created, resp1.StatusCode);
        var c1 = (await resp1.Content.ReadFromJsonAsync<CredentialDto>())!;
        Assert.Equal($"CRD-{year}-0001", c1.CredentialNumber);
        Assert.Equal("Active", c1.Status);
        Assert.Equal("Active", c1.EffectiveStatus);
        Assert.InRange((c1.ExpiresAt - c1.IssuedAt).TotalDays, 360, 370);

        // Issuing a second current credential for the same student is rejected with 409
        var dupResp = await PostJsonWithCsrfAsync(client, "/api/credentials", new IssueCredentialRequest(student1), csrf);
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // Past expiration date rejected with 400
        var pastResp = await PostJsonWithCsrfAsync(
            client,
            "/api/credentials",
            new IssueCredentialRequest(student2, DateTime.UtcNow.AddDays(-1)),
            csrf);
        Assert.Equal(HttpStatusCode.BadRequest, pastResp.StatusCode);

        // Second student gets CRD-YYYY-0002 and distinct cryptographic token
        var resp2 = await PostJsonWithCsrfAsync(client, "/api/credentials", new IssueCredentialRequest(student2), csrf);
        Assert.Equal(HttpStatusCode.Created, resp2.StatusCode);
        var c2 = (await resp2.Content.ReadFromJsonAsync<CredentialDto>())!;
        Assert.Equal($"CRD-{year}-0002", c2.CredentialNumber);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        var entities = await db.Credentials.AsNoTracking().OrderBy(c => c.CredentialNumber).ToListAsync();
        Assert.Equal(2, entities.Count);
        Assert.NotEqual(entities[0].VerificationToken, entities[1].VerificationToken);
        Assert.Equal(43, entities[0].VerificationToken.Length); // 32 random bytes Base64Url without padding
        Assert.DoesNotContain("+", entities[0].VerificationToken);
        Assert.DoesNotContain("/", entities[0].VerificationToken);

        var logs = await db.AuditLogs.AsNoTracking().Where(a => a.Action == "CredentialIssued").ToListAsync();
        Assert.Equal(2, logs.Count);
        Assert.DoesNotContain(logs, l => (l.NewValues ?? string.Empty).Contains(entities[0].VerificationToken, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => (l.NewValues ?? string.Empty).Contains(entities[1].VerificationToken, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Issue_RejectsInactiveStudent_PerD005()
    {
        await SeedUserAsync("reg-inactive@northbridge.edu", Roles.Registrar);
        var programId = await SeedProgramAsync("CS-402", "Computer Science");
        var inactiveStudent = await SeedStudentAsync(programId, "STU-2026-0010", "DOC-C201", isActive: false);

        using var client = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(client, "reg-inactive@northbridge.edu");

        var resp = await PostJsonWithCsrfAsync(client, "/api/credentials", new IssueCredentialRequest(inactiveStudent), csrf);
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task Renew_PreservesPreviousAsSupersededWithLink_WorksForExpired_RejectsSuspended()
    {
        await SeedUserAsync("reg-renew@northbridge.edu", Roles.Registrar);
        var programId = await SeedProgramAsync("ENG-401", "Engineering");
        var studentId = await SeedStudentAsync(programId, "STU-2026-0020", "DOC-C301", isActive: true);

        using var client = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(client, "reg-renew@northbridge.edu");

        // Issue initial credential
        var issueResp = await PostJsonWithCsrfAsync(client, "/api/credentials", new IssueCredentialRequest(studentId), csrf);
        var first = (await issueResp.Content.ReadFromJsonAsync<CredentialDto>())!;

        // Renew active credential => old becomes Superseded pointing to new Active credential
        var renew1Resp = await PostEmptyWithCsrfAsync(client, $"/api/credentials/{first.Id}/renew", csrf);
        Assert.Equal(HttpStatusCode.Created, renew1Resp.StatusCode);
        var second = (await renew1Resp.Content.ReadFromJsonAsync<CredentialDto>())!;
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal("Active", second.EffectiveStatus);

        // Force second credential into derived Expired state in DB (Active + past ExpiresAt)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
            var entity = await db.Credentials.SingleAsync(c => c.Id == second.Id);
            entity.IssuedAt = DateTime.UtcNow.AddYears(-2);
            entity.ExpiresAt = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }

        var expiredView = await client.GetFromJsonAsync<CredentialDto>($"/api/credentials/{second.Id}");
        Assert.Equal("Active", expiredView!.Status);
        Assert.Equal("Expired", expiredView.EffectiveStatus);

        // Renew expired credential succeeds
        var renew2Resp = await PostJsonWithCsrfAsync(
            client,
            $"/api/credentials/{second.Id}/renew",
            new RenewCredentialRequest(DateTime.UtcNow.AddMonths(18)),
            csrf);
        Assert.Equal(HttpStatusCode.Created, renew2Resp.StatusCode);
        var third = (await renew2Resp.Content.ReadFromJsonAsync<CredentialDto>())!;

        // Suspend third credential => renewal must be rejected (cannot bypass Admin reactivation)
        var suspendResp = await PostEmptyWithCsrfAsync(client, $"/api/credentials/{third.Id}/suspend", csrf);
        Assert.Equal(HttpStatusCode.OK, suspendResp.StatusCode);

        var renewSuspendedResp = await PostEmptyWithCsrfAsync(client, $"/api/credentials/{third.Id}/renew", csrf);
        Assert.Equal(HttpStatusCode.Conflict, renewSuspendedResp.StatusCode);

        // History preserves all 3 credentials with ReplacedBy links intact
        var history = await client.GetFromJsonAsync<List<CredentialDto>>($"/api/students/{studentId}/credentials");
        Assert.Equal(3, history!.Count);
        var firstInHistory = history.Single(c => c.Id == first.Id);
        Assert.Equal("Superseded", firstInHistory.Status);
        Assert.Equal(second.Id, firstInHistory.ReplacedByCredentialId);
        Assert.Equal(second.CredentialNumber, firstInHistory.ReplacedByCredentialNumber);

        var secondInHistory = history.Single(c => c.Id == second.Id);
        Assert.Equal("Superseded", secondInHistory.Status);
        Assert.Equal(third.Id, secondInHistory.ReplacedByCredentialId);
    }

    [Fact]
    public async Task LifecyclePermissions_EnforceD009_AndPermanentRevocation()
    {
        await SeedUserAsync("admin-life@northbridge.edu", Roles.Admin);
        await SeedUserAsync("reg-life@northbridge.edu", Roles.Registrar);
        await SeedUserAsync("ver-life@northbridge.edu", Roles.Verifier);
        var programId = await SeedProgramAsync("BIO-401", "Biology");
        var studentId = await SeedStudentAsync(programId, "STU-2026-0030", "DOC-C401", isActive: true);

        using var regClient = CreateClient();
        var regCsrf = await SignInAndGetCsrfAsync(regClient, "reg-life@northbridge.edu");

        var issued = (await (await PostJsonWithCsrfAsync(
            regClient,
            "/api/credentials",
            new IssueCredentialRequest(studentId),
            regCsrf)).Content.ReadFromJsonAsync<CredentialDto>())!;

        // Registrar suspends (allowed per D-009)
        var suspendedResp = await PostEmptyWithCsrfAsync(regClient, $"/api/credentials/{issued.Id}/suspend", regCsrf);
        Assert.Equal(HttpStatusCode.OK, suspendedResp.StatusCode);
        Assert.Equal("Suspended", (await suspendedResp.Content.ReadFromJsonAsync<CredentialDto>())!.EffectiveStatus);

        // Registrar cannot reactivate or revoke (403 per D-009)
        Assert.Equal(HttpStatusCode.Forbidden, (await PostEmptyWithCsrfAsync(regClient, $"/api/credentials/{issued.Id}/reactivate", regCsrf)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostEmptyWithCsrfAsync(regClient, $"/api/credentials/{issued.Id}/revoke", regCsrf)).StatusCode);

        // Verifier cannot access credentials endpoints (403)
        using var verClient = CreateClient();
        await SignInAndGetCsrfAsync(verClient, "ver-life@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await verClient.GetAsync("/api/credentials")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await verClient.GetAsync($"/api/students/{studentId}/credentials")).StatusCode);

        // Unauthenticated gets 401
        using var anonClient = CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/credentials")).StatusCode);

        // Admin reactivates suspended credential
        using var adminClient = CreateClient();
        var adminCsrf = await SignInAndGetCsrfAsync(adminClient, "admin-life@northbridge.edu");

        var reactResp = await PostEmptyWithCsrfAsync(adminClient, $"/api/credentials/{issued.Id}/reactivate", adminCsrf);
        Assert.Equal(HttpStatusCode.OK, reactResp.StatusCode);
        Assert.Equal("Active", (await reactResp.Content.ReadFromJsonAsync<CredentialDto>())!.EffectiveStatus);

        // Admin revokes permanently
        var revokeResp = await PostEmptyWithCsrfAsync(adminClient, $"/api/credentials/{issued.Id}/revoke", adminCsrf);
        Assert.Equal(HttpStatusCode.OK, revokeResp.StatusCode);
        Assert.Equal("Revoked", (await revokeResp.Content.ReadFromJsonAsync<CredentialDto>())!.EffectiveStatus);

        // Revoked credential cannot be reactivated or renewed
        Assert.Equal(HttpStatusCode.Conflict, (await PostEmptyWithCsrfAsync(adminClient, $"/api/credentials/{issued.Id}/reactivate", adminCsrf)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostEmptyWithCsrfAsync(adminClient, $"/api/credentials/{issued.Id}/renew", adminCsrf)).StatusCode);

        // Issuing a new credential after revocation is allowed and preserves revoked history
        var newIssueResp = await PostJsonWithCsrfAsync(regClient, "/api/credentials", new IssueCredentialRequest(studentId), regCsrf);
        Assert.Equal(HttpStatusCode.Created, newIssueResp.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        var actions = await db.AuditLogs.AsNoTracking().Select(a => a.Action).ToListAsync();
        Assert.Contains("CredentialIssued", actions);
        Assert.Contains("CredentialSuspended", actions);
        Assert.Contains("CredentialReactivated", actions);
        Assert.Contains("CredentialRevoked", actions);
    }

    [Fact]
    public async Task List_SupportsSearchEffectiveStatusCurrentOnlyAndPagination()
    {
        await SeedUserAsync("admin-list@northbridge.edu", Roles.Admin);
        var programId = await SeedProgramAsync("MATH-401", "Mathematics");
        var s1 = await SeedStudentAsync(programId, "STU-2026-0041", "DOC-C501", isActive: true);
        var s2 = await SeedStudentAsync(programId, "STU-2026-0042", "DOC-C502", isActive: true);

        using var client = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(client, "admin-list@northbridge.edu");

        var c1 = (await (await PostJsonWithCsrfAsync(client, "/api/credentials", new IssueCredentialRequest(s1), csrf)).Content.ReadFromJsonAsync<CredentialDto>())!;
        await PostEmptyWithCsrfAsync(client, $"/api/credentials/{c1.Id}/renew", csrf);
        var c2 = (await (await PostJsonWithCsrfAsync(client, "/api/credentials", new IssueCredentialRequest(s2), csrf)).Content.ReadFromJsonAsync<CredentialDto>())!;

        var superseded = await client.GetFromJsonAsync<PagedResponse<CredentialDto>>("/api/credentials?effectiveStatus=Superseded");
        Assert.Equal(c1.Id, Assert.Single(superseded!.Items).Id);

        var currentOnly = await client.GetFromJsonAsync<PagedResponse<CredentialDto>>("/api/credentials?currentOnly=true");
        Assert.Equal(2, currentOnly!.TotalCount);

        var searchByNumber = await client.GetFromJsonAsync<PagedResponse<CredentialDto>>($"/api/credentials?search={c2.CredentialNumber}");
        Assert.Equal(c2.Id, Assert.Single(searchByNumber!.Items).Id);

        var page1 = await client.GetFromJsonAsync<PagedResponse<CredentialDto>>("/api/credentials?page=1&pageSize=2");
        Assert.Equal(3, page1!.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);
    }

    private HttpClient CreateClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    private async Task<string> SeedUserAsync(string email, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = $"Test {role}",
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        Assert.True((await userManager.CreateAsync(user, StrongPassword)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded);
        return user.Id;
    }

    private async Task<Guid> SeedProgramAsync(string code, string name)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        var now = DateTime.UtcNow;
        var program = new AcademicProgram { Id = Guid.NewGuid(), Code = code, Name = name, IsActive = true, CreatedAt = now, UpdatedAt = now };
        db.AcademicPrograms.Add(program);
        await db.SaveChangesAsync();
        return program.Id;
    }

    private async Task<Guid> SeedStudentAsync(Guid programId, string code, string doc, bool isActive)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        var now = DateTime.UtcNow;
        var student = new Student
        {
            Id = Guid.NewGuid(),
            StudentCode = code,
            FirstName = "Student",
            LastName = code,
            DocumentNumber = doc,
            Email = $"{code.ToLowerInvariant()}@northbridge.edu",
            ProgramId = programId,
            EnrollmentDate = now,
            IsActive = isActive,
            DeactivatedAt = isActive ? null : now,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Students.Add(student);
        await db.SaveChangesAsync();
        return student.Id;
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

    private static async Task<HttpResponseMessage> PostEmptyWithCsrfAsync(HttpClient client, string url, string csrf)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(req);
    }
}
