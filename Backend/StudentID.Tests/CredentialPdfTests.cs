using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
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

public sealed partial class CredentialPdfTests : IDisposable
{
    private const string StrongPassword = "TestPassword#2026";
    // Valid 1x1 RGB PNG (decoded cleanly by Skia/QuestPDF)
    private static readonly byte[] ValidOneByOnePng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNgYGAAAAAEAAH2FzhVAAAAAElFTkSuQmCC");

    private readonly string _databasePath;
    private readonly string _photosPath;
    private readonly WebApplicationFactory<Program> _factory;

    [GeneratedRegex(@"/MediaBox\s*\[\s*0(?:\.0+)?\s+0(?:\.0+)?\s+([0-9.]+)\s+([0-9.]+)\s*\]", RegexOptions.CultureInvariant)]
    private static partial Regex MediaBoxRegex();

    public CredentialPdfTests()
    {
        var runId = Guid.NewGuid().ToString("N");
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentid-pdf-{runId}.db");
        _photosPath = Path.Combine(Path.GetTempPath(), $"studentid-pdf-photos-{runId}");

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
    public async Task CardPreviewAndPdf_EnforceAuth_AndProduceTwoPageExactCr80Pdf()
    {
        await SeedUserAsync("reg-pdf@northbridge.edu", Roles.Registrar);
        await SeedUserAsync("ver-pdf@northbridge.edu", Roles.Verifier);

        using var regClient = CreateClient();
        var regCsrf = await SignInAndGetCsrfAsync(regClient, "reg-pdf@northbridge.edu");
        var (_, credential) = await CreateStudentAndCredentialAsync(
            regClient,
            regCsrf,
            "Ada",
            "Lovelace",
            "DOC-PDF-101",
            "Computer Science and Engineering");

        // Anonymous => 401
        using var anonClient = CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync($"/api/credentials/{credential.Id}/card")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync($"/api/credentials/{credential.Id}/pdf")).StatusCode);

        // Verifier => 403
        using var verClient = CreateClient();
        await SignInAndGetCsrfAsync(verClient, "ver-pdf@northbridge.edu");
        Assert.Equal(HttpStatusCode.Forbidden, (await verClient.GetAsync($"/api/credentials/{credential.Id}/card")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await verClient.GetAsync($"/api/credentials/{credential.Id}/pdf")).StatusCode);

        // Registrar => 200 card preview with exact CR80 metadata
        var card = await regClient.GetFromJsonAsync<CredentialCardDto>($"/api/credentials/{credential.Id}/card");
        Assert.NotNull(card);
        Assert.Equal(85.60, card.CardWidthMm, precision: 2);
        Assert.Equal(53.98, card.CardHeightMm, precision: 2);
        Assert.Equal("Northbridge Institute", card.InstitutionName);
        Assert.Equal("Ada", card.StudentFirstName);
        Assert.Equal("Lovelace", card.StudentLastName);
        Assert.Equal(credential.CredentialNumber, card.CredentialNumber);
        Assert.Equal($"/api/credentials/{credential.Id}/qr?format=svg", card.QrCodeUrl);
        Assert.Equal($"/api/credentials/{credential.Id}/pdf", card.PdfDownloadUrl);

        // Registrar => 200 PDF with 2 exact CR80 pages (242.65 pt x 153.01 pt)
        var pdfResp = await regClient.GetAsync(card.PdfDownloadUrl);
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", pdfResp.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains($"{credential.CredentialNumber}.pdf", pdfResp.Content.Headers.ContentDisposition?.FileName ?? string.Empty);

        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        var pdfText = Encoding.Latin1.GetString(pdfBytes);
        Assert.StartsWith("%PDF-", pdfText);
        Assert.Contains("%%EOF", pdfText);

        var mediaBoxes = MediaBoxRegex().Matches(pdfText);
        Assert.Equal(2, mediaBoxes.Count);

        const double expectedWidthPt = 85.60 * 72.0 / 25.4;  // 242.6457 pt
        const double expectedHeightPt = 53.98 * 72.0 / 25.4; // 153.0142 pt
        foreach (Match match in mediaBoxes)
        {
            var widthPt = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var heightPt = double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            Assert.InRange(widthPt, expectedWidthPt - 0.5, expectedWidthPt + 0.5);
            Assert.InRange(heightPt, expectedHeightPt - 0.5, expectedHeightPt + 0.5);
        }
    }

    [Fact]
    public async Task PdfExport_WithRealPhotoAndLongText_RendersWithoutOverflow_AndUnknownReturns404()
    {
        await SeedUserAsync("admin-pdf@northbridge.edu", Roles.Admin);
        using var client = CreateClient();
        var csrf = await SignInAndGetCsrfAsync(client, "admin-pdf@northbridge.edu");

        var (studentId, credential) = await CreateStudentAndCredentialAsync(
            client,
            csrf,
            "Maximiliano Alejandro",
            "Fernandez-Villalobos de la Cruz",
            "DOC-PDF-202",
            "Bachelor of Science in Distributed Systems and Information Security Engineering");

        using (var form = new MultipartFormDataContent())
        using (var img = new ByteArrayContent(ValidOneByOnePng))
        {
            img.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(img, "file", "portrait.png");
            using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/students/{studentId}/photo") { Content = form };
            req.Headers.Add("X-CSRF-TOKEN", csrf);
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
        }

        var pdfResp = await client.GetAsync($"/api/credentials/{credential.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var bytes = await pdfResp.Content.ReadAsByteArrayAsync();
        var pdfText = Encoding.Latin1.GetString(bytes);
        Assert.StartsWith("%PDF-", pdfText);
        Assert.Equal(2, MediaBoxRegex().Matches(pdfText).Count);

        // Unknown credential ID returns 404 on both endpoints
        var unknownId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/credentials/{unknownId}/card")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/credentials/{unknownId}/pdf")).StatusCode);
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

    private async Task<(Guid StudentId, CredentialDto Credential)> CreateStudentAndCredentialAsync(
        HttpClient client,
        string csrf,
        string firstName,
        string lastName,
        string documentNumber,
        string programName)
    {
        Guid programId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
            var now = DateTime.UtcNow;
            var program = new AcademicProgram
            {
                Id = Guid.NewGuid(),
                Code = $"PRG-{await db.AcademicPrograms.CountAsync() + 1:D3}",
                Name = programName,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.AcademicPrograms.Add(program);
            await db.SaveChangesAsync();
            programId = program.Id;
        }

        using var createStuReq = new HttpRequestMessage(HttpMethod.Post, "/api/students")
        {
            Content = JsonContent.Create(new CreateStudentRequest(
                firstName,
                lastName,
                documentNumber,
                $"{documentNumber.ToLowerInvariant()}@northbridge.edu",
                null,
                programId,
                new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)))
        };
        createStuReq.Headers.Add("X-CSRF-TOKEN", csrf);
        var stuResp = await client.SendAsync(createStuReq);
        Assert.Equal(HttpStatusCode.Created, stuResp.StatusCode);
        var student = (await stuResp.Content.ReadFromJsonAsync<StudentDetailDto>())!;

        using var issueReq = new HttpRequestMessage(HttpMethod.Post, "/api/credentials")
        {
            Content = JsonContent.Create(new IssueCredentialRequest(student.Id))
        };
        issueReq.Headers.Add("X-CSRF-TOKEN", csrf);
        var credResp = await client.SendAsync(issueReq);
        Assert.Equal(HttpStatusCode.Created, credResp.StatusCode);
        var credential = (await credResp.Content.ReadFromJsonAsync<CredentialDto>())!;

        return (student.Id, credential);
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
}
