using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using StudentID.Core.DTOs;
using StudentID.Core.Entities;
using StudentID.Core.Enums;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed partial class VerificationService(
    StudentDbContext db,
    VerificationRateLimiter rateLimiter,
    IPhotoStorageService photoStorage) : IVerificationService
{
    private const string DefaultInstitutionName = "Northbridge Institute";

    [GeneratedRegex("^[A-Za-z0-9_-]{16,128}$", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();

    [GeneratedRegex(@"^CRD-\d{4}-\d{4,}$", RegexOptions.CultureInvariant)]
    private static partial Regex CredentialNumberPattern();

    public async Task<VerificationResult> VerifyByTokenAsync(
        string rawToken,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var (allowed, retryAfterSeconds) = await rateLimiter.TryAcquireAsync(actorUserId, cancellationToken);
        if (!allowed)
        {
            return new VerificationResult(
                VerificationCallStatus.RateLimited,
                ErrorMessage: "Too many verification requests. Please wait before trying again.",
                RetryAfterSeconds: retryAfterSeconds);
        }

        var token = rawToken?.Trim() ?? string.Empty;
        var now = DateTime.UtcNow;

        if (!TokenPattern().IsMatch(token))
        {
            await RecordAuditAsync(
                actorUserId,
                entityId: null,
                now,
                new
                {
                    method = "token",
                    outcome = "malformed",
                    shortHash = ComputeShortHash(token)
                },
                cancellationToken);

            return new VerificationResult(
                VerificationCallStatus.MalformedInput,
                ErrorMessage: "Malformed verification token.");
        }

        var row = await ProjectVerificationRows(
                db.Credentials.AsNoTracking().Where(c => c.VerificationToken == token))
            .SingleOrDefaultAsync(cancellationToken);

        return await EvaluateAndAuditAsync(row, method: "token", submittedValue: token, actorUserId, now, cancellationToken);
    }

    public async Task<VerificationResult> VerifyByCredentialNumberAsync(
        string rawCredentialNumber,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var (allowed, retryAfterSeconds) = await rateLimiter.TryAcquireAsync(actorUserId, cancellationToken);
        if (!allowed)
        {
            return new VerificationResult(
                VerificationCallStatus.RateLimited,
                ErrorMessage: "Too many verification requests. Please wait before trying again.",
                RetryAfterSeconds: retryAfterSeconds);
        }

        var normalizedNumber = (rawCredentialNumber ?? string.Empty).Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;

        if (!CredentialNumberPattern().IsMatch(normalizedNumber))
        {
            await RecordAuditAsync(
                actorUserId,
                entityId: null,
                now,
                new
                {
                    method = "credential_number",
                    outcome = "malformed",
                    shortHash = ComputeShortHash(normalizedNumber)
                },
                cancellationToken);

            return new VerificationResult(
                VerificationCallStatus.MalformedInput,
                ErrorMessage: "Malformed credential number. Expected format CRD-YYYY-NNNN.");
        }

        var row = await ProjectVerificationRows(
                db.Credentials.AsNoTracking().Where(c => c.CredentialNumber == normalizedNumber))
            .SingleOrDefaultAsync(cancellationToken);

        return await EvaluateAndAuditAsync(
            row,
            method: "credential_number",
            submittedValue: normalizedNumber,
            actorUserId,
            now,
            cancellationToken);
    }

    public async Task<PhotoFileResult?> GetCredentialPhotoAsync(
        string rawCredentialNumber,
        CancellationToken cancellationToken = default)
    {
        var normalizedNumber = (rawCredentialNumber ?? string.Empty).Trim().ToUpperInvariant();
        if (!CredentialNumberPattern().IsMatch(normalizedNumber))
        {
            return null;
        }

        var photoPath = await db.Credentials
            .AsNoTracking()
            .Where(c => c.CredentialNumber == normalizedNumber)
            .Select(c => c.Student.PhotoPath)
            .SingleOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(photoPath)
            ? null
            : photoStorage.OpenRead(photoPath);
    }

    private static IQueryable<VerificationCredentialRow> ProjectVerificationRows(IQueryable<Credential> query) =>
        query.Select(c => new VerificationCredentialRow(
            c.Id,
            c.CredentialNumber,
            c.VerificationToken,
            c.Status,
            c.ExpiresAt,
            c.Student.FirstName,
            c.Student.LastName,
            c.Student.StudentCode,
            c.Student.PhotoPath,
            c.Student.IsActive,
            c.Student.Program.Name));

    private async Task<VerificationResult> EvaluateAndAuditAsync(
        VerificationCredentialRow? row,
        string method,
        string submittedValue,
        string actorUserId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (row is null)
        {
            await RecordAuditAsync(
                actorUserId,
                entityId: null,
                now,
                new
                {
                    method,
                    outcome = "not_found",
                    shortHash = ComputeShortHash(submittedValue)
                },
                cancellationToken);

            return new VerificationResult(
                VerificationCallStatus.Ok,
                new VerificationResponse("not_found", IsValid: false, CheckedAt: now, Credential: null));
        }

        var outcome = DetermineOutcome(row.Status, row.ExpiresAt, row.StudentIsActive, now);
        var displayStatus = row.Status == CredentialStatus.Active && row.ExpiresAt <= now
            ? "Expired"
            : row.Status.ToString();

        var institutionName = await db.InstitutionSettings
            .AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => s.InstitutionName)
            .SingleOrDefaultAsync(cancellationToken) ?? DefaultInstitutionName;

        var hasPhoto = !string.IsNullOrWhiteSpace(row.PhotoPath);
        var credentialDto = new VerifiedCredentialDto(
            row.FirstName,
            row.LastName,
            row.StudentCode,
            institutionName,
            row.ProgramName,
            row.CredentialNumber,
            displayStatus,
            row.ExpiresAt,
            hasPhoto,
            hasPhoto ? $"/api/verify/credentials/{Uri.EscapeDataString(row.CredentialNumber)}/photo" : null);

        await RecordAuditAsync(
            actorUserId,
            entityId: row.Id,
            now,
            new
            {
                method,
                outcome,
                credentialNumber = row.CredentialNumber
            },
            cancellationToken);

        return new VerificationResult(
            VerificationCallStatus.Ok,
            new VerificationResponse(outcome, IsValid: outcome == "valid", CheckedAt: now, Credential: credentialDto));
    }

    private async Task RecordAuditAsync(
        string actorUserId,
        Guid? entityId,
        DateTime timestamp,
        object payload,
        CancellationToken cancellationToken)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "CredentialVerified",
            EntityType = "Credential",
            EntityId = entityId,
            Timestamp = timestamp,
            NewValues = JsonSerializer.Serialize(payload)
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string DetermineOutcome(
        CredentialStatus status,
        DateTime expiresAt,
        bool studentIsActive,
        DateTime utcNow)
    {
        if (status is CredentialStatus.Revoked or CredentialStatus.Superseded)
        {
            return "revoked";
        }

        if (status == CredentialStatus.Suspended)
        {
            return "suspended";
        }

        if (!studentIsActive)
        {
            return "student_inactive";
        }

        if (expiresAt <= utcNow)
        {
            return "expired";
        }

        return "valid";
    }

    // D-010: SHA-256 truncated to 16 lowercase hex characters for nonexistent/malformed inputs.
    public static string ComputeShortHash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes)[..16];
    }

    private sealed record VerificationCredentialRow(
        Guid Id,
        string CredentialNumber,
        string VerificationToken,
        CredentialStatus Status,
        DateTime ExpiresAt,
        string FirstName,
        string LastName,
        string StudentCode,
        string? PhotoPath,
        bool StudentIsActive,
        string ProgramName);
}
