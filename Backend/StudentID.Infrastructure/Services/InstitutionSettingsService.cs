using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentID.Core.DTOs;
using StudentID.Core.Entities;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class InstitutionSettingsService(
    StudentDbContext db,
    IPhotoStorageService photoStorage) : IInstitutionSettingsService
{
    public async Task<InstitutionSettingsDto?> GetAsync(CancellationToken cancellationToken = default)
    {
        var row = await db.InstitutionSettings
            .AsNoTracking()
            .Where(s => s.Id == 1)
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : ToDto(row);
    }

    public async Task<InstitutionBrandingDto?> GetBrandingAsync(CancellationToken cancellationToken = default)
    {
        var row = await db.InstitutionSettings
            .AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => new { s.InstitutionName, s.LogoPath, s.UpdatedAt })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var hasLogo = !string.IsNullOrWhiteSpace(row.LogoPath);
        return new InstitutionBrandingDto(
            row.InstitutionName,
            hasLogo,
            hasLogo ? "/api/institution-settings/logo" : null,
            row.UpdatedAt);
    }

    public async Task<ServiceResult<InstitutionSettingsDto>> UpdateAsync(
        UpdateInstitutionSettingsRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var settings = await db.InstitutionSettings.SingleOrDefaultAsync(s => s.Id == 1, cancellationToken);
        if (settings is null)
        {
            return ServiceResult<InstitutionSettingsDto>.NotFound("Institution settings record not found.");
        }

        var name = request.InstitutionName.Trim();
        var instructions = request.VerificationInstructions.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(instructions))
        {
            return ServiceResult<InstitutionSettingsDto>.Validation(
                "Institution name and verification instructions are required.");
        }

        if (request.DefaultCredentialValidityMonths < 1 || request.DefaultCredentialValidityMonths > 120)
        {
            return ServiceResult<InstitutionSettingsDto>.Validation(
                "Default credential validity must be between 1 and 120 months.");
        }

        var previous = new
        {
            settings.InstitutionName,
            settings.VerificationInstructions,
            settings.DefaultCredentialValidityMonths
        };
        var now = DateTime.UtcNow;

        settings.InstitutionName = name;
        settings.VerificationInstructions = instructions;
        settings.DefaultCredentialValidityMonths = request.DefaultCredentialValidityMonths;
        settings.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "InstitutionSettingsUpdated",
            EntityType = "InstitutionSettings",
            EntityId = null,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(previous),
            NewValues = JsonSerializer.Serialize(new
            {
                settings.InstitutionName,
                settings.VerificationInstructions,
                settings.DefaultCredentialValidityMonths
            })
        });

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<InstitutionSettingsDto>.Ok(ToDto(settings));
    }

    public async Task<ServiceResult<InstitutionSettingsDto>> UploadLogoAsync(
        Stream content,
        long contentLength,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var settings = await db.InstitutionSettings.SingleOrDefaultAsync(s => s.Id == 1, cancellationToken);
        if (settings is null)
        {
            return ServiceResult<InstitutionSettingsDto>.NotFound("Institution settings record not found.");
        }

        var saved = await photoStorage.SaveAsync(content, contentLength, cancellationToken);
        if (!saved.IsSuccess || saved.Value is null)
        {
            return ServiceResult<InstitutionSettingsDto>.Validation(saved.ErrorMessage ?? "Invalid logo file.");
        }

        var previousLogoPath = settings.LogoPath;
        var now = DateTime.UtcNow;
        settings.LogoPath = saved.Value;
        settings.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "InstitutionSettingsUpdated",
            EntityType = "InstitutionSettings",
            EntityId = null,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(new { hasLogo = !string.IsNullOrWhiteSpace(previousLogoPath) }),
            NewValues = JsonSerializer.Serialize(new { hasLogo = true })
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            photoStorage.DeleteIfExists(saved.Value);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousLogoPath))
        {
            photoStorage.DeleteIfExists(previousLogoPath);
        }

        return ServiceResult<InstitutionSettingsDto>.Ok(ToDto(settings));
    }

    public async Task<PhotoFileResult?> GetLogoAsync(CancellationToken cancellationToken = default)
    {
        var logoPath = await db.InstitutionSettings
            .AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => s.LogoPath)
            .SingleOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(logoPath)
            ? null
            : photoStorage.OpenRead(logoPath);
    }

    private static InstitutionSettingsDto ToDto(InstitutionSettings settings)
    {
        var hasLogo = !string.IsNullOrWhiteSpace(settings.LogoPath);
        return new InstitutionSettingsDto(
            settings.InstitutionName,
            hasLogo,
            hasLogo ? "/api/institution-settings/logo" : null,
            settings.VerificationInstructions,
            settings.DefaultCredentialValidityMonths,
            settings.UpdatedAt);
    }
}
