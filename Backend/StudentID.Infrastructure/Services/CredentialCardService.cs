using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using StudentID.Core.DTOs;
using StudentID.Core.Enums;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class CredentialCardService(
    StudentDbContext db,
    IQrCodeService qrCodeService,
    IPhotoStorageService photoStorage) : ICredentialCardService
{
    public const float Cr80WidthMm = 85.60f;
    public const float Cr80HeightMm = 53.98f;

    private const string DefaultInstitutionName = "Northbridge Institute";
    private const string DefaultVerificationInstructions =
        "Verification must be performed by authorized institutional staff who must sign in to StudentID.";

    private const string ColorPrimary = "#252A31";
    private const string ColorAccent = "#557C9E";
    private const string ColorSurface = "#FFFFFF";
    private const string ColorBackground = "#F5F6F7";
    private const string ColorInk = "#20252B";
    private const string ColorMuted = "#78818C";
    private const string ColorBorder = "#E1E4E8";

    static CredentialCardService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<CredentialCardDto?> GetCardPreviewAsync(
        Guid credentialId,
        CancellationToken cancellationToken = default)
    {
        var data = await LoadCardDataAsync(credentialId, cancellationToken);
        if (data is null)
        {
            return null;
        }

        var utcNow = DateTime.UtcNow;
        var effectiveStatus = data.Status == CredentialStatus.Active && data.ExpiresAt <= utcNow
            ? "Expired"
            : data.Status.ToString();
        var hasPhoto = !string.IsNullOrWhiteSpace(data.PhotoPath);
        var hasLogo = !string.IsNullOrWhiteSpace(data.LogoPath);

        return new CredentialCardDto(
            data.CredentialId,
            data.StudentId,
            data.InstitutionName,
            hasLogo,
            hasLogo ? "/api/institution-settings/logo" : null,
            data.VerificationInstructions,
            data.FirstName,
            data.LastName,
            data.StudentCode,
            data.ProgramCode,
            data.ProgramName,
            hasPhoto,
            hasPhoto ? $"/api/students/{data.StudentId}/photo" : null,
            data.CredentialNumber,
            data.IssuedAt,
            data.ExpiresAt,
            data.Status.ToString(),
            effectiveStatus,
            $"/api/credentials/{data.CredentialId}/qr?format=svg",
            $"/api/credentials/{data.CredentialId}/pdf",
            Cr80WidthMm,
            Cr80HeightMm);
    }

    public async Task<PdfFileResult?> GeneratePdfAsync(
        Guid credentialId,
        CancellationToken cancellationToken = default)
    {
        var data = await LoadCardDataAsync(credentialId, cancellationToken);
        if (data is null)
        {
            return null;
        }

        var qrPngBytes = qrCodeService.GeneratePng(data.VerificationToken, pixelsPerModule: 8);
        var photoBytes = LoadPhotoBytes(data.PhotoPath);
        var logoBytes = LoadPhotoBytes(data.LogoPath);
        var initials = BuildInitials(data.FirstName, data.LastName);
        var monogram = BuildInstitutionMonogram(data.InstitutionName);

        var cr80PageSize = new PageSize(Cr80WidthMm, Cr80HeightMm, Unit.Millimetre);

        var pdfBytes = Document.Create(container =>
        {
            // Page 1 — FRONT (exact CR80 85.60 mm x 53.98 mm)
            container.Page(page =>
            {
                page.Size(cr80PageSize);
                page.Margin(0);
                page.PageColor(ColorSurface);
                page.DefaultTextStyle(style => style.FontColor(ColorInk).FontSize(7.5f));

                page.Header().Column(head =>
                {
                    head.Item()
                        .Background(ColorPrimary)
                        .PaddingHorizontal(4, Unit.Millimetre)
                        .PaddingVertical(2.2f, Unit.Millimetre)
                        .Row(header =>
                        {
                            header.ConstantItem(7, Unit.Millimetre)
                                .Height(7, Unit.Millimetre)
                                .Background(logoBytes is not null ? ColorSurface : ColorAccent)
                                .Padding(logoBytes is not null ? 0.5f : 0f, Unit.Millimetre)
                                .AlignMiddle()
                                .AlignCenter()
                                .Element(logoBox =>
                                {
                                    if (logoBytes is not null)
                                    {
                                        logoBox.Image(logoBytes).FitArea();
                                    }
                                    else
                                    {
                                        logoBox.Text(monogram)
                                            .FontColor(ColorSurface)
                                            .FontSize(7f)
                                            .Bold();
                                    }
                                });

                            header.ConstantItem(2.5f, Unit.Millimetre);

                            header.RelativeItem()
                                .AlignMiddle()
                                .Column(titles =>
                                {
                                    titles.Item()
                                        .Text(data.InstitutionName)
                                        .FontColor(ColorSurface)
                                        .FontSize(8.2f)
                                        .SemiBold()
                                        .ClampLines(1);
                                    titles.Item()
                                        .Text("STUDENT IDENTIFICATION")
                                        .FontColor(ColorBorder)
                                        .FontSize(5.2f)
                                        .LetterSpacing(0.08f);
                                });
                        });

                    head.Item().Height(0.7f, Unit.Millimetre).Background(ColorAccent);
                });

                page.Content()
                    .PaddingHorizontal(4, Unit.Millimetre)
                    .PaddingVertical(2.8f, Unit.Millimetre)
                    .AlignMiddle()
                    .Row(body =>
                    {
                        body.ConstantItem(20, Unit.Millimetre)
                            .AlignMiddle()
                            .Height(25, Unit.Millimetre)
                            .Border(0.5f)
                            .BorderColor(ColorBorder)
                            .Background(ColorBackground)
                            .Element(photoBox =>
                            {
                                if (photoBytes is not null)
                                {
                                    // FitArea preserves original aspect ratio without distortion.
                                    photoBox.AlignCenter().AlignMiddle().Image(photoBytes).FitArea();
                                }
                                else
                                {
                                    photoBox.AlignCenter().AlignMiddle()
                                        .Text(initials)
                                        .FontSize(12)
                                        .SemiBold()
                                        .FontColor(ColorMuted);
                                }
                            });

                        body.ConstantItem(3.5f, Unit.Millimetre);

                        body.RelativeItem().AlignMiddle().Column(info =>
                        {
                            info.Spacing(1.2f, Unit.Millimetre);

                            info.Item()
                                .Text($"{data.FirstName} {data.LastName}")
                                .FontSize(9.5f)
                                .SemiBold()
                                .FontColor(ColorPrimary)
                                .ClampLines(2);

                            info.Item().Column(codeBlock =>
                            {
                                codeBlock.Item()
                                    .Text("STUDENT CODE")
                                    .FontSize(5f)
                                    .FontColor(ColorMuted)
                                    .LetterSpacing(0.06f);
                                codeBlock.Item()
                                    .Text(data.StudentCode)
                                    .FontSize(7.8f)
                                    .SemiBold()
                                    .FontColor(ColorPrimary);
                            });

                            info.Item().Column(programBlock =>
                            {
                                programBlock.Item()
                                    .Text("ACADEMIC PROGRAM")
                                    .FontSize(5f)
                                    .FontColor(ColorMuted)
                                    .LetterSpacing(0.06f);
                                programBlock.Item()
                                    .Text($"{data.ProgramName} ({data.ProgramCode})")
                                    .FontSize(6.8f)
                                    .FontColor(ColorInk)
                                    .ClampLines(2);
                            });
                        });
                    });

                page.Footer()
                    .BorderTop(0.5f)
                    .BorderColor(ColorBorder)
                    .Background(ColorBackground)
                    .PaddingHorizontal(4, Unit.Millimetre)
                    .PaddingVertical(1.4f, Unit.Millimetre)
                    .Row(footer =>
                    {
                        footer.RelativeItem()
                            .Text(data.InstitutionName)
                            .FontSize(5.4f)
                            .FontColor(ColorMuted)
                            .ClampLines(1);
                        footer.AutoItem()
                            .Text(data.CredentialNumber)
                            .FontSize(5.6f)
                            .SemiBold()
                            .FontColor(ColorPrimary);
                    });
            });

            // Page 2 — BACK (exact CR80 85.60 mm x 53.98 mm)
            container.Page(page =>
            {
                page.Size(cr80PageSize);
                page.Margin(0);
                page.PageColor(ColorSurface);
                page.DefaultTextStyle(style => style.FontColor(ColorInk).FontSize(7f));

                page.Header()
                    .Height(2, Unit.Millimetre)
                    .Background(ColorPrimary);

                page.Content()
                    .PaddingHorizontal(4, Unit.Millimetre)
                    .PaddingVertical(2.8f, Unit.Millimetre)
                    .AlignMiddle()
                    .Row(row =>
                    {
                        row.ConstantItem(24, Unit.Millimetre)
                            .AlignMiddle()
                            .Column(qrCol =>
                            {
                                qrCol.Item()
                                    .Width(23, Unit.Millimetre)
                                    .Height(23, Unit.Millimetre)
                                    .Border(0.5f)
                                    .BorderColor(ColorBorder)
                                    .Background(ColorSurface)
                                    .Padding(1, Unit.Millimetre)
                                    .Image(qrPngBytes)
                                    .FitArea();
                                qrCol.Item()
                                    .PaddingTop(1, Unit.Millimetre)
                                    .AlignCenter()
                                    .Text("SCAN TO VERIFY")
                                    .FontSize(4.8f)
                                    .FontColor(ColorMuted)
                                    .LetterSpacing(0.06f);
                            });

                        row.ConstantItem(3.5f, Unit.Millimetre);

                        row.RelativeItem().AlignMiddle().Column(meta =>
                        {
                            meta.Spacing(1.6f, Unit.Millimetre);

                            meta.Item().Column(num =>
                            {
                                num.Item().Text("CREDENTIAL NUMBER").FontSize(5f).FontColor(ColorMuted).LetterSpacing(0.06f);
                                num.Item().Text(data.CredentialNumber).FontSize(8.2f).SemiBold().FontColor(ColorPrimary);
                            });

                            meta.Item().Row(dates =>
                            {
                                dates.RelativeItem().Column(issued =>
                                {
                                    issued.Item().Text("ISSUED").FontSize(5f).FontColor(ColorMuted).LetterSpacing(0.06f);
                                    issued.Item().Text(data.IssuedAt.ToString("yyyy-MM-dd")).FontSize(7.2f).SemiBold();
                                });
                                dates.RelativeItem().Column(expires =>
                                {
                                    expires.Item().Text("EXPIRES").FontSize(5f).FontColor(ColorMuted).LetterSpacing(0.06f);
                                    expires.Item().Text(data.ExpiresAt.ToString("yyyy-MM-dd")).FontSize(7.2f).SemiBold();
                                });
                            });

                            meta.Item()
                                .BorderTop(0.5f)
                                .BorderColor(ColorBorder)
                                .PaddingTop(1.4f, Unit.Millimetre)
                                .Text(data.VerificationInstructions)
                                .FontSize(5.4f)
                                .LineHeight(1.2f)
                                .FontColor(ColorMuted)
                                .ClampLines(4);
                        });
                    });

                page.Footer()
                    .BorderTop(0.5f)
                    .BorderColor(ColorBorder)
                    .Background(ColorBackground)
                    .PaddingHorizontal(4, Unit.Millimetre)
                    .PaddingVertical(1.4f, Unit.Millimetre)
                    .Text($"{data.InstitutionName} · Authorized Institutional Verification Only")
                    .FontSize(5.2f)
                    .FontColor(ColorMuted)
                    .ClampLines(1);
            });
        }).GeneratePdf();

        return new PdfFileResult(pdfBytes, $"{data.CredentialNumber}.pdf");
    }

    private async Task<CardDataRow?> LoadCardDataAsync(Guid credentialId, CancellationToken cancellationToken)
    {
        var credential = await db.Credentials
            .AsNoTracking()
            .Where(c => c.Id == credentialId)
            .Select(c => new
            {
                c.Id,
                c.StudentId,
                c.CredentialNumber,
                c.VerificationToken,
                c.IssuedAt,
                c.ExpiresAt,
                c.Status,
                c.Student.FirstName,
                c.Student.LastName,
                c.Student.StudentCode,
                c.Student.PhotoPath,
                ProgramCode = c.Student.Program.Code,
                ProgramName = c.Student.Program.Name
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (credential is null)
        {
            return null;
        }

        var settings = await db.InstitutionSettings
            .AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => new { s.InstitutionName, s.LogoPath, s.VerificationInstructions })
            .SingleOrDefaultAsync(cancellationToken);

        return new CardDataRow(
            credential.Id,
            credential.StudentId,
            credential.CredentialNumber,
            credential.VerificationToken,
            credential.IssuedAt,
            credential.ExpiresAt,
            credential.Status,
            credential.FirstName,
            credential.LastName,
            credential.StudentCode,
            credential.PhotoPath,
            credential.ProgramCode,
            credential.ProgramName,
            settings?.InstitutionName ?? DefaultInstitutionName,
            settings?.LogoPath,
            settings?.VerificationInstructions ?? DefaultVerificationInstructions);
    }

    private byte[]? LoadPhotoBytes(string? photoPath)
    {
        if (string.IsNullOrWhiteSpace(photoPath))
        {
            return null;
        }

        var photo = photoStorage.OpenRead(photoPath);
        if (photo is null)
        {
            return null;
        }

        using (photo.Stream)
        using (var ms = new MemoryStream())
        {
            photo.Stream.CopyTo(ms);
            return ms.ToArray();
        }
    }

    private static string BuildInitials(string firstName, string lastName)
    {
        var first = string.IsNullOrWhiteSpace(firstName) ? "" : firstName.Trim()[..1];
        var last = string.IsNullOrWhiteSpace(lastName) ? "" : lastName.Trim()[..1];
        var combined = $"{first}{last}".ToUpperInvariant();
        return string.IsNullOrWhiteSpace(combined) ? "ID" : combined;
    }

    private static string BuildInstitutionMonogram(string institutionName)
    {
        var words = institutionName
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length >= 2)
        {
            return $"{words[0][0]}{words[1][0]}".ToUpperInvariant();
        }
        return institutionName.Length >= 2
            ? institutionName[..2].ToUpperInvariant()
            : "ID";
    }

    private sealed record CardDataRow(
        Guid CredentialId,
        Guid StudentId,
        string CredentialNumber,
        string VerificationToken,
        DateTime IssuedAt,
        DateTime ExpiresAt,
        CredentialStatus Status,
        string FirstName,
        string LastName,
        string StudentCode,
        string? PhotoPath,
        string ProgramCode,
        string ProgramName,
        string InstitutionName,
        string? LogoPath,
        string VerificationInstructions);
}
