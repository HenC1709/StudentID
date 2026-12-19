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
using StudentID.Infrastructure.Identity;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Tests;

public sealed class StudentTests : IDisposable
{
    private const string StrongPassword = "TestPassword#2026";
    private readonly string _databasePath;
    private readonly string _photosPath;
    private readonly WebApplicationFactory<Program> _factory;

    public StudentTests()
    {
        var runId = Guid.NewGuid().ToString("N");
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentid-students-{runId}.db");
        _photosPath = Path.Combine(Path.GetTempPath(), $"studentid-photos-{runId}");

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
    public async Task Programs_AdminCreatesAndUpdates_RegistrarListsOnly_VerifierDenied403()
    {
        await SeedUserAsync("admin-p@northbridge.edu", Roles.Admin);
        await SeedUserAsync("registrar-p@northbridge.edu", Roles.Registrar);
        await SeedUserAsync("verifier-p@northbridge.edu", Roles.Verifier);

        using var adminClient = CreateClient();
        var adminCsrf = await SignInAndGetCsrfAsync(adminClient, "admin-p@northbridge.edu");

        var createResp = await PostJsonWithCsrfAsync(
            adminClient,
            "/api/programs",
            new CreateAcademicProgramRequest("cs-101", "Computer Science"),
            adminCsrf);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<AcademicProgramDto>();
        Assert.NotNull(created);
        Assert.Equal("CS-101", created.Code);
        Assert.True(created.IsActive);

        // Duplicate code rejected with 409
        var dupResp = await PostJsonWithCsrfAsync(
            adminClient,
            "/api/programs",
            new CreateAcademicProgramRequest("CS-101", "Duplicate"),
            adminCsrf);
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // Admin updates program
        var updateResp = await PutJsonWithCsrfAsync(
            adminClient,
            $"/api/programs/{created.Id}",
            new UpdateAcademicProgramRequest("CS-101", "B.Sc. Computer Science", true),
            adminCsrf);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);

        // Registrar can list, cannot create (403)
        using var registrarClient = CreateClient();
        var regCsrf = await SignInAndGetCsrfAsync(registrarClient, "registrar-p@northbridge.edu");
        var listResp = await registrarClient.GetAsync("/api/programs");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var list = await listResp.Content.ReadFromJsonAsync<List<AcademicProgramDto>>();
        Assert.Single(list!);

        var regCreateResp = await PostJsonWithCsrfAsync(
            registrarClient,
            "/api/programs",
            new CreateAcademicProgramRequest("ENG-101", "Engineering"),
            regCsrf);
        Assert.Equal(HttpStatusCode.Forbidden, regCreateResp.StatusCode);

        // Verifier cannot list programs (403)
        using var verifierClient = CreateClient();
        await SignInAndGetCsrfAsync(verifierClient, "verifier-p@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await verifierClient.GetAsync("/api/programs")).StatusCode);
    }

    [Fact]
    public async Task Students_CreateGeneratesSequentialCode_AllowsDuplicateEmail_RejectsDuplicateDocument()
    {
        await SeedUserAsync("registrar-s@northbridge.edu", Roles.Registrar);
        var programId = await SeedProgramAsync("CS-201", "Software Engineering");

        using var client = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(client, "registrar-s@northbridge.edu");

        var year = DateTime.UtcNow.Year;
        var firstResp = await PostJsonWithCsrfAsync(
            client,
            "/api/students",
            new CreateStudentRequest("Ada", "Lovelace", "doc-1001", "shared@northbridge.edu", "+1-555-0100", programId, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)),
            csrf);
        Assert.Equal(HttpStatusCode.Created, firstResp.StatusCode);
        var first = await firstResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(first);
        Assert.Equal($"STU-{year}-0001", first.StudentCode);
        Assert.Equal("DOC-1001", first.DocumentNumber);
        Assert.Equal("None", first.CurrentCredentialStatus);

        // Second student with same Email (allowed per D-008) gets STU-YYYY-0002
        var secondResp = await PostJsonWithCsrfAsync(
            client,
            "/api/students",
            new CreateStudentRequest("Grace", "Hopper", "DOC-1002", "shared@northbridge.edu", null, programId, new DateTime(2026, 2, 2, 0, 0, 0, DateTimeKind.Utc)),
            csrf);
        Assert.Equal(HttpStatusCode.Created, secondResp.StatusCode);
        var second = await secondResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(second);
        Assert.Equal($"STU-{year}-0002", second.StudentCode);

        // Duplicate document (case-insensitive) rejected with 409
        var dupDocResp = await PostJsonWithCsrfAsync(
            client,
            "/api/students",
            new CreateStudentRequest("Alan", "Turing", "  doc-1001  ", "alan@northbridge.edu", null, programId, new DateTime(2026, 2, 3, 0, 0, 0, DateTimeKind.Utc)),
            csrf);
        Assert.Equal(HttpStatusCode.Conflict, dupDocResp.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        Assert.Equal(2, await db.AuditLogs.CountAsync(a => a.Action == "StudentCreated" && a.EntityType == "Student"));
    }

    [Fact]
    public async Task Students_UpdateAndLogicalDeactivate_PreservesCredentialsAndWritesAudit()
    {
        var actorId = await SeedUserAsync("admin-u@northbridge.edu", Roles.Admin);
        var prog1 = await SeedProgramAsync("MATH-1", "Mathematics");
        var prog2 = await SeedProgramAsync("PHYS-1", "Physics");

        using var client = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(client, "admin-u@northbridge.edu");

        var createResp = await PostJsonWithCsrfAsync(
            client,
            "/api/students",
            new CreateStudentRequest("Marie", "Curie", "DOC-2001", "marie@northbridge.edu", null, prog1, new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc)),
            csrf);
        var created = (await createResp.Content.ReadFromJsonAsync<StudentDetailDto>())!;

        // Attach an Active credential directly in DB to verify D-005 (deactivating student does NOT alter credential)
        Guid credentialId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
            var cred = new Credential
            {
                Id = Guid.NewGuid(),
                StudentId = created.Id,
                CredentialNumber = "CRD-2026-0001",
                VerificationToken = "tok-active-0001",
                IssuedAt = DateTime.UtcNow.AddDays(-1),
                ExpiresAt = DateTime.UtcNow.AddYears(1),
                Status = CredentialStatus.Active,
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            };
            credentialId = cred.Id;
            db.Credentials.Add(cred);
            await db.SaveChangesAsync();
        }

        // Edit student
        var editResp = await PutJsonWithCsrfAsync(
            client,
            $"/api/students/{created.Id}",
            new UpdateStudentRequest("Marie", "Sklodowska-Curie", "DOC-2001", "m.curie@northbridge.edu", "+1-555-9999", prog2, new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc)),
            csrf);
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);
        var edited = (await editResp.Content.ReadFromJsonAsync<StudentDetailDto>())!;
        Assert.Equal("Sklodowska-Curie", edited.LastName);
        Assert.Equal("PHYS-1", edited.ProgramCode);
        Assert.Equal("Active", edited.CurrentCredentialStatus);

        // Logical deactivate
        using var deactReq = new HttpRequestMessage(HttpMethod.Post, $"/api/students/{created.Id}/deactivate");
        deactReq.Headers.Add("X-CSRF-TOKEN", csrf);
        var deactResp = await client.SendAsync(deactReq);
        Assert.Equal(HttpStatusCode.OK, deactResp.StatusCode);
        var deactivated = (await deactResp.Content.ReadFromJsonAsync<StudentDetailDto>())!;
        Assert.False(deactivated.IsActive);
        Assert.NotNull(deactivated.DeactivatedAt);

        // Second deactivation returns 409 Conflict
        using var secondDeact = new HttpRequestMessage(HttpMethod.Post, $"/api/students/{created.Id}/deactivate");
        secondDeact.Headers.Add("X-CSRF-TOKEN", csrf);
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(secondDeact)).StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
            var cred = await db.Credentials.AsNoTracking().SingleAsync(c => c.Id == credentialId);
            Assert.Equal(CredentialStatus.Active, cred.Status);

            var logs = await db.AuditLogs.AsNoTracking().Where(a => a.EntityId == created.Id).ToListAsync();
            Assert.Contains(logs, l => l.Action == "StudentUpdated" && l.ActorUserId == actorId && l.PreviousValues != null && l.NewValues != null);
            Assert.Contains(logs, l => l.Action == "StudentDeactivated" && l.ActorUserId == actorId);
        }
    }

    [Fact]
    public async Task Students_SearchFilterAndPagination_WorkWithDerivedCredentialStatuses()
    {
        await SeedUserAsync("registrar-f@northbridge.edu", Roles.Registrar);
        var progCs = await SeedProgramAsync("CS-300", "Computer Science");
        var progArt = await SeedProgramAsync("ART-300", "Fine Arts");

        using var client = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(client, "registrar-f@northbridge.edu");

        var sActive = await CreateStudentViaApiAsync(client, csrf, "Alice", "Active", "DOC-3001", "alice@northbridge.edu", progCs);
        var sExpired = await CreateStudentViaApiAsync(client, csrf, "Bob", "Expired", "DOC-3002", "bob@northbridge.edu", progCs);
        var sSuspended = await CreateStudentViaApiAsync(client, csrf, "Cara", "Suspended", "DOC-3003", "cara@northbridge.edu", progArt);
        var sRevoked = await CreateStudentViaApiAsync(client, csrf, "Dan", "Revoked", "DOC-3004", "dan@northbridge.edu", progArt);
        var sNone = await CreateStudentViaApiAsync(client, csrf, "Eva", "NoCard", "DOC-3005", "eva@northbridge.edu", progArt);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
            var now = DateTime.UtcNow;
            db.Credentials.AddRange(
                new Credential { Id = Guid.NewGuid(), StudentId = sActive.Id, CredentialNumber = "CRD-2026-0101", VerificationToken = "t-101", IssuedAt = now.AddDays(-5), ExpiresAt = now.AddDays(300), Status = CredentialStatus.Active, CreatedAt = now.AddDays(-5) },
                new Credential { Id = Guid.NewGuid(), StudentId = sExpired.Id, CredentialNumber = "CRD-2026-0102", VerificationToken = "t-102", IssuedAt = now.AddYears(-2), ExpiresAt = now.AddDays(-1), Status = CredentialStatus.Active, CreatedAt = now.AddYears(-2) },
                new Credential { Id = Guid.NewGuid(), StudentId = sSuspended.Id, CredentialNumber = "CRD-2026-0103", VerificationToken = "t-103", IssuedAt = now.AddDays(-10), ExpiresAt = now.AddDays(300), Status = CredentialStatus.Suspended, CreatedAt = now.AddDays(-10) },
                new Credential { Id = Guid.NewGuid(), StudentId = sRevoked.Id, CredentialNumber = "CRD-2026-0104", VerificationToken = "t-104", IssuedAt = now.AddDays(-10), ExpiresAt = now.AddDays(300), Status = CredentialStatus.Revoked, CreatedAt = now.AddDays(-10) });
            await db.SaveChangesAsync();
        }

        // Filter by program
        var byProgram = await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>($"/api/students?programId={progCs}");
        Assert.Equal(2, byProgram!.TotalCount);

        // Filter by derived Expired status
        var byExpired = await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>("/api/students?credentialStatus=Expired");
        var expiredItem = Assert.Single(byExpired!.Items);
        Assert.Equal(sExpired.Id, expiredItem.Id);
        Assert.Equal("Expired", expiredItem.CurrentCredentialStatus);

        // Filter by Active, Suspended, Revoked, None
        Assert.Equal(sActive.Id, Assert.Single((await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>("/api/students?credentialStatus=Active"))!.Items).Id);
        Assert.Equal(sSuspended.Id, Assert.Single((await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>("/api/students?credentialStatus=Suspended"))!.Items).Id);
        Assert.Equal(sRevoked.Id, Assert.Single((await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>("/api/students?credentialStatus=Revoked"))!.Items).Id);
        Assert.Equal(sNone.Id, Assert.Single((await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>("/api/students?credentialStatus=None"))!.Items).Id);

        // Search by partial document / name
        var searchResult = await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>("/api/students?search=DOC-3003");
        Assert.Equal(sSuspended.Id, Assert.Single(searchResult!.Items).Id);

        // Pagination (5 total, pageSize 2 => 3 pages)
        var page1 = await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>("/api/students?page=1&pageSize=2");
        var page3 = await client.GetFromJsonAsync<PagedResponse<StudentListItemDto>>("/api/students?page=3&pageSize=2");
        Assert.Equal(5, page1!.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);
        Assert.Single(page3!.Items);
    }

    [Fact]
    public async Task Students_PhotoUpload_ValidatesMagicBytesSizeAndAuth()
    {
        await SeedUserAsync("registrar-img@northbridge.edu", Roles.Registrar);
        await SeedUserAsync("verifier-img@northbridge.edu", Roles.Verifier);
        var programId = await SeedProgramAsync("DES-100", "Design");

        using var regClient = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(regClient, "registrar-img@northbridge.edu");
        var student = await CreateStudentViaApiAsync(regClient, csrf, "Frida", "Kahlo", "DOC-4001", "frida@northbridge.edu", programId);

        // Spoofed file claiming to be JPEG with text bytes => 400
        var spoofResp = await UploadPhotoAsync(regClient, student.Id, "fake.jpg", "image/jpeg", "not-an-image"u8.ToArray(), csrf);
        Assert.Equal(HttpStatusCode.BadRequest, spoofResp.StatusCode);

        // Oversized (> 2 MB) valid PNG header => 400
        var oversized = new byte[(2 * 1024 * 1024) + 16];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(oversized, 0);
        var bigResp = await UploadPhotoAsync(regClient, student.Id, "big.png", "image/png", oversized, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, bigResp.StatusCode);

        // Valid PNG magic bytes => 200 and stored outside wwwroot
        var validPng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        var okResp = await UploadPhotoAsync(regClient, student.Id, "../../evil.png", "image/png", validPng, csrf);
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        var updated = (await okResp.Content.ReadFromJsonAsync<StudentDetailDto>())!;
        Assert.True(updated.HasPhoto);
        Assert.Equal($"/api/students/{student.Id}/photo", updated.PhotoUrl);
        Assert.Single(Directory.GetFiles(_photosPath));

        // Authenticated Registrar can retrieve photo with nosniff + image/png
        var getPhotoResp = await regClient.GetAsync(updated.PhotoUrl);
        Assert.Equal(HttpStatusCode.OK, getPhotoResp.StatusCode);
        Assert.Equal("image/png", getPhotoResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", getPhotoResp.Headers.GetValues("X-Content-Type-Options").Single());

        // Replacing with valid WebP removes previous file
        var validWebp = new byte[] { 0x52, 0x49, 0x46, 0x46, 0x10, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50, 0x38, 0x20 };
        var replaceResp = await UploadPhotoAsync(regClient, student.Id, "avatar.webp", "image/webp", validWebp, csrf);
        Assert.Equal(HttpStatusCode.OK, replaceResp.StatusCode);
        Assert.Single(Directory.GetFiles(_photosPath));

        // Unauthenticated => 401; Verifier => 403
        using var anonClient = CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync(updated.PhotoUrl)).StatusCode);

        using var verifierClient = CreateClient();
        await SignInAndGetCsrfAsync(verifierClient, "verifier-img@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await verifierClient.GetAsync(updated.PhotoUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await verifierClient.GetAsync("/api/students")).StatusCode);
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
        var created = await userManager.CreateAsync(user, StrongPassword);
        Assert.True(created.Succeeded);
        var added = await userManager.AddToRoleAsync(user, role);
        Assert.True(added.Succeeded);
        return user.Id;
    }

    private async Task<Guid> SeedProgramAsync(string code, string name)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        var now = DateTime.UtcNow;
        var program = new AcademicProgram
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = name,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.AcademicPrograms.Add(program);
        await db.SaveChangesAsync();
        return program.Id;
    }

    private static async Task<string> SignInAndGetCsrfAsync(HttpClient client, string email)
    {
        var anonCsrf = (await client.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf"))!.Token;
        using var loginReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, StrongPassword))
        };
        loginReq.Headers.Add("X-CSRF-TOKEN", anonCsrf);
        var loginResp = await client.SendAsync(loginReq);
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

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

    private static async Task<StudentDetailDto> CreateStudentViaApiAsync(
        HttpClient client, string csrf, string firstName, string lastName, string doc, string email, Guid programId)
    {
        var resp = await PostJsonWithCsrfAsync(
            client,
            "/api/students",
            new CreateStudentRequest(firstName, lastName, doc, email, null, programId, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)),
            csrf);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<StudentDetailDto>())!;
    }

    private static async Task<HttpResponseMessage> UploadPhotoAsync(
        HttpClient client, Guid studentId, string fileName, string mediaType, byte[] bytes, string csrf)
    {
        using var content = new MultipartFormDataContent();
        using var byteContent = new ByteArrayContent(bytes);
        byteContent.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        content.Add(byteContent, "file", fileName);

        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/students/{studentId}/photo") { Content = content };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(req);
    }
}
