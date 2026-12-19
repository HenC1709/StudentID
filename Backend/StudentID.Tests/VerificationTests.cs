using System.Net;
using System.Net.Http.Headers;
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
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Identity;
using StudentID.Infrastructure.Persistence;
using StudentID.Infrastructure.Services;

namespace StudentID.Tests;

public sealed class VerificationTests : IDisposable
{
    private const string StrongPassword = "TestPassword#2026";
    private readonly string _databasePath;
    private readonly string _photosPath;
    private readonly WebApplicationFactory<Program> _factory;

    public VerificationTests()
    {
        var runId = Guid.NewGuid().ToString("N");
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentid-verify-{runId}.db");
        _photosPath = Path.Combine(Path.GetTempPath(), $"studentid-verify-photos-{runId}");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_databasePath}",
                    ["Storage:PhotosPath"] = _photosPath,
                    ["Frontend:BaseUrl"] = "http://localhost:5173",
                    ["RateLimiting:VerifyPermitLimit"] = "30",
                    ["RateLimiting:VerifyWindowSeconds"] = "60"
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
    public async Task Verification_EnforcesD001_Anonymous401_Registrar403_VerifierAndAdmin200()
    {
        await SeedUserAsync("admin-v1@northbridge.edu", Roles.Admin);
        await SeedUserAsync("reg-v1@northbridge.edu", Roles.Registrar);
        await SeedUserAsync("ver-v1@northbridge.edu", Roles.Verifier);

        var (studentId, credentialId, number, token) = await SeedStudentWithCredentialAsync(
            "DOC-V101", "secret-email@northbridge.edu", "+1-555-7777", isStudentActive: true, CredentialStatus.Active, expiresInDays: 90);

        // Anonymous => 401 on all verification endpoints
        using var anonClient = CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync($"/api/verify/{token}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync($"/api/verify/by-number/{number}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync($"/api/verify/credentials/{number}/photo")).StatusCode);

        // Registrar => 403 on all verification endpoints (D-001)
        using var regClient = CreateClient();
        await SignInAsync(regClient, "reg-v1@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await regClient.GetAsync($"/api/verify/{token}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await regClient.GetAsync($"/api/verify/by-number/{number}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await regClient.GetAsync($"/api/verify/credentials/{number}/photo")).StatusCode);

        // Verifier => 200 valid, zero sensitive fields exposed
        using var verClient = CreateClient();
        await SignInAsync(verClient, "ver-v1@northbridge.edu");
        var verResp = await verClient.GetAsync($"/api/verify/{token}");
        Assert.Equal(HttpStatusCode.OK, verResp.StatusCode);
        var rawJson = await verResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("DOC-V101", rawJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret-email@northbridge.edu", rawJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("+1-555-7777", rawJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(studentId.ToString(), rawJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(credentialId.ToString(), rawJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(token, rawJson, StringComparison.OrdinalIgnoreCase);

        var body = await verResp.Content.ReadFromJsonAsync<VerificationResponse>();
        Assert.NotNull(body);
        Assert.Equal("valid", body.Outcome);
        Assert.True(body.IsValid);
        Assert.Equal("Northbridge Institute", body.Credential!.InstitutionName);
        Assert.Equal(number, body.Credential.CredentialNumber);

        // Admin => 200 valid (D-001)
        using var adminClient = CreateClient();
        await SignInAsync(adminClient, "admin-v1@northbridge.edu");
        var adminResp = await adminClient.GetAsync($"/api/verify/by-number/{number}");
        Assert.Equal(HttpStatusCode.OK, adminResp.StatusCode);
        var adminBody = await adminResp.Content.ReadFromJsonAsync<VerificationResponse>();
        Assert.Equal("valid", adminBody!.Outcome);
    }

    [Fact]
    public async Task Verification_DistinguishesAllOutcomes_AndRejectsMalformedInputsWith400()
    {
        await SeedUserAsync("ver-v2@northbridge.edu", Roles.Verifier);

        var (_, _, _, validToken) = await SeedStudentWithCredentialAsync("DOC-V201", "a@nb.edu", null, true, CredentialStatus.Active, 60);
        var (_, _, _, expiredToken) = await SeedStudentWithCredentialAsync("DOC-V202", "b@nb.edu", null, true, CredentialStatus.Active, -2);
        var (_, _, _, suspendedToken) = await SeedStudentWithCredentialAsync("DOC-V203", "c@nb.edu", null, true, CredentialStatus.Suspended, 60);
        var (_, _, _, revokedToken) = await SeedStudentWithCredentialAsync("DOC-V204", "d@nb.edu", null, true, CredentialStatus.Revoked, 60);
        var (_, _, _, supersededToken) = await SeedStudentWithCredentialAsync("DOC-V205", "e@nb.edu", null, true, CredentialStatus.Superseded, 60);
        var (_, _, _, inactiveStudentToken) = await SeedStudentWithCredentialAsync("DOC-V206", "f@nb.edu", null, false, CredentialStatus.Active, 60);

        using var client = CreateClient();
        await SignInAsync(client, "ver-v2@northbridge.edu");

        Assert.Equal("valid", (await client.GetFromJsonAsync<VerificationResponse>($"/api/verify/{validToken}"))!.Outcome);

        var expired = (await client.GetFromJsonAsync<VerificationResponse>($"/api/verify/{expiredToken}"))!;
        Assert.Equal("expired", expired.Outcome);
        Assert.False(expired.IsValid);
        Assert.Equal("Expired", expired.Credential!.Status);

        var suspended = (await client.GetFromJsonAsync<VerificationResponse>($"/api/verify/{suspendedToken}"))!;
        Assert.Equal("suspended", suspended.Outcome);
        Assert.False(suspended.IsValid);

        var revoked = (await client.GetFromJsonAsync<VerificationResponse>($"/api/verify/{revokedToken}"))!;
        Assert.Equal("revoked", revoked.Outcome);
        Assert.False(revoked.IsValid);

        var superseded = (await client.GetFromJsonAsync<VerificationResponse>($"/api/verify/{supersededToken}"))!;
        Assert.Equal("revoked", superseded.Outcome);
        Assert.False(superseded.IsValid);
        Assert.Equal("Superseded", superseded.Credential!.Status);

        var inactiveStudent = (await client.GetFromJsonAsync<VerificationResponse>($"/api/verify/{inactiveStudentToken}"))!;
        Assert.Equal("student_inactive", inactiveStudent.Outcome);
        Assert.False(inactiveStudent.IsValid);

        // Nonexistent opaque token => 200 with outcome "not_found" and null credential
        const string nonexistentToken = "NonExistentOpaqueToken_1234567890ABCDEF";
        var notFound = (await client.GetFromJsonAsync<VerificationResponse>($"/api/verify/{nonexistentToken}"))!;
        Assert.Equal("not_found", notFound.Outcome);
        Assert.False(notFound.IsValid);
        Assert.Null(notFound.Credential);

        // Malformed token & credential number => 400 Bad Request
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/verify/short")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/verify/by-number/BAD-NUMBER")).StatusCode);

        // Verify audit recorded every attempt and stored only 16-hex ShortHash for nonexistent token
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        var auditLogs = await db.AuditLogs.AsNoTracking().Where(a => a.Action == "CredentialVerified").ToListAsync();
        Assert.Equal(9, auditLogs.Count);

        var expectedHash = VerificationService.ComputeShortHash(nonexistentToken);
        Assert.Equal(16, expectedHash.Length);
        Assert.Contains(auditLogs, a => a.EntityId == null && (a.NewValues ?? string.Empty).Contains(expectedHash, StringComparison.Ordinal));
        Assert.DoesNotContain(auditLogs, a => (a.NewValues ?? string.Empty).Contains(nonexistentToken, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Verification_ServesAuthenticatedPhotoViaCredentialNumber_AndGeneratesQrCode()
    {
        await SeedUserAsync("admin-v3@northbridge.edu", Roles.Admin);
        await SeedUserAsync("ver-v3@northbridge.edu", Roles.Verifier);

        var (studentId, credentialId, number, token) = await SeedStudentWithCredentialAsync(
            "DOC-V301", "photo@nb.edu", null, true, CredentialStatus.Active, 90);

        // Admin uploads a valid PNG photo for the student
        using var adminClient = CreateClient();
        await SignInAsync(adminClient, "admin-v3@northbridge.edu");
        var adminCsrf = (await adminClient.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf"))!.Token;
        var validPng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        using (var form = new MultipartFormDataContent())
        using (var bytes = new ByteArrayContent(validPng))
        {
            bytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(bytes, "file", "student.png");
            using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/students/{studentId}/photo") { Content = form };
            req.Headers.Add("X-CSRF-TOKEN", adminCsrf);
            Assert.Equal(HttpStatusCode.OK, (await adminClient.SendAsync(req)).StatusCode);
        }

        // Verifier checks credential and fetches photo through credential-bound endpoint (D-014)
        using var verClient = CreateClient();
        await SignInAsync(verClient, "ver-v3@northbridge.edu");
        var verifyResp = (await verClient.GetFromJsonAsync<VerificationResponse>($"/api/verify/{token}"))!;
        Assert.True(verifyResp.Credential!.HasPhoto);
        Assert.Equal($"/api/verify/credentials/{number}/photo", verifyResp.Credential.PhotoUrl);

        var photoResp = await verClient.GetAsync(verifyResp.Credential.PhotoUrl);
        Assert.Equal(HttpStatusCode.OK, photoResp.StatusCode);
        Assert.Equal("image/png", photoResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", photoResp.Headers.GetValues("X-Content-Type-Options").Single());

        // QR code endpoint returns real PNG and SVG (Admin/Registrar only, Verifier => 403)
        var qrPngResp = await adminClient.GetAsync($"/api/credentials/{credentialId}/qr");
        Assert.Equal(HttpStatusCode.OK, qrPngResp.StatusCode);
        Assert.Equal("image/png", qrPngResp.Content.Headers.ContentType?.MediaType);
        var pngBytes = await qrPngResp.Content.ReadAsByteArrayAsync();
        Assert.True(pngBytes.Length > 100);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, pngBytes[..4]);

        var qrSvgResp = await adminClient.GetAsync($"/api/credentials/{credentialId}/qr?format=svg");
        Assert.Equal(HttpStatusCode.OK, qrSvgResp.StatusCode);
        Assert.Contains("<svg", await qrSvgResp.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.Forbidden, (await verClient.GetAsync($"/api/credentials/{credentialId}/qr")).StatusCode);

        using var scope = _factory.Services.CreateScope();
        var qrService = scope.ServiceProvider.GetRequiredService<IQrCodeService>();
        Assert.Equal($"http://localhost:5173/verify/{token}", qrService.BuildVerificationUrl(token));
    }

    [Fact]
    public async Task Verification_RateLimit_Enforces30PerMinutePerAuthenticatedUser()
    {
        await SeedUserAsync("ver-rl1@northbridge.edu", Roles.Verifier);
        await SeedUserAsync("ver-rl2@northbridge.edu", Roles.Verifier);
        var (_, _, number, token) = await SeedStudentWithCredentialAsync("DOC-V401", "rl@nb.edu", null, true, CredentialStatus.Active, 90);

        using var user1Client = CreateClient();
        await SignInAsync(user1Client, "ver-rl1@northbridge.edu");

        // 30 requests across both endpoints succeed for user 1
        for (var i = 0; i < 15; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await user1Client.GetAsync($"/api/verify/{token}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await user1Client.GetAsync($"/api/verify/by-number/{number}")).StatusCode);
        }

        // 31st request for user 1 returns 429 Too Many Requests with Retry-After
        var blockedResp = await user1Client.GetAsync($"/api/verify/{token}");
        Assert.Equal(HttpStatusCode.TooManyRequests, blockedResp.StatusCode);
        Assert.True(blockedResp.Headers.Contains("Retry-After"));

        // User 2 has an independent bucket and succeeds
        using var user2Client = CreateClient();
        await SignInAsync(user2Client, "ver-rl2@northbridge.edu");
        Assert.Equal(HttpStatusCode.OK, (await user2Client.GetAsync($"/api/verify/{token}")).StatusCode);
    }

    private HttpClient CreateClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    private async Task SeedUserAsync(string email, string role)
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
    }

    private async Task<(Guid StudentId, Guid CredentialId, string Number, string Token)> SeedStudentWithCredentialAsync(
        string docNumber,
        string email,
        string? phone,
        bool isStudentActive,
        CredentialStatus status,
        int expiresInDays)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        var now = DateTime.UtcNow;

        var program = await db.AcademicPrograms.FirstOrDefaultAsync();
        if (program is null)
        {
            program = new AcademicProgram
            {
                Id = Guid.NewGuid(),
                Code = "CS-500",
                Name = "Computer Science",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.AcademicPrograms.Add(program);
        }

        var seq = await db.Students.CountAsync() + 1;
        var student = new Student
        {
            Id = Guid.NewGuid(),
            StudentCode = $"STU-2026-{seq:D4}",
            FirstName = "Ada",
            LastName = $"Student{seq}",
            DocumentNumber = docNumber,
            Email = email,
            Phone = phone,
            ProgramId = program.Id,
            EnrollmentDate = now.AddMonths(-6),
            IsActive = isStudentActive,
            DeactivatedAt = isStudentActive ? null : now.AddDays(-1),
            CreatedAt = now,
            UpdatedAt = now
        };

        var credSeq = await db.Credentials.CountAsync() + 1;
        var number = $"CRD-2026-{credSeq:D4}";
        var token = $"OpaqueVerifyToken_{Guid.NewGuid():N}";
        var issuedAt = expiresInDays < 0 ? now.AddYears(-2) : now.AddDays(-10);
        var expiresAt = now.AddDays(expiresInDays);

        var credential = new Credential
        {
            Id = Guid.NewGuid(),
            StudentId = student.Id,
            CredentialNumber = number,
            VerificationToken = token,
            IssuedAt = issuedAt,
            ExpiresAt = expiresAt,
            Status = status,
            CreatedAt = issuedAt
        };

        db.Students.Add(student);
        db.Credentials.Add(credential);
        await db.SaveChangesAsync();

        return (student.Id, credential.Id, number, token);
    }

    private static async Task SignInAsync(HttpClient client, string email)
    {
        var csrf = (await client.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf"))!.Token;
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, StrongPassword))
        };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
    }
}
