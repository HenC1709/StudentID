using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentID.Core.DTOs;
using StudentID.Core.Entities;
using StudentID.Core.Enums;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class CredentialService(StudentDbContext db) : ICredentialService
{
    private const int DefaultValidityMonthsFallback = 12;

    public async Task<PagedResponse<CredentialDto>> ListAsync(
        CredentialQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var utcNow = DateTime.UtcNow;

        var credentialsQuery = db.Credentials.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            credentialsQuery = credentialsQuery.Where(c =>
                c.CredentialNumber.ToLower().Contains(term)
                || c.Student.StudentCode.ToLower().Contains(term)
                || c.Student.FirstName.ToLower().Contains(term)
                || c.Student.LastName.ToLower().Contains(term)
                || (c.Student.FirstName + " " + c.Student.LastName).ToLower().Contains(term));
        }

        if (query.CurrentOnly)
        {
            credentialsQuery = credentialsQuery.Where(c =>
                c.Status == CredentialStatus.Active || c.Status == CredentialStatus.Suspended);
        }

        if (!string.IsNullOrWhiteSpace(query.EffectiveStatus))
        {
            credentialsQuery = ApplyEffectiveStatusFilter(credentialsQuery, query.EffectiveStatus.Trim(), utcNow);
        }

        var totalCount = await credentialsQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        var rows = await credentialsQuery
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.CredentialNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CredentialRow(
                c.Id,
                c.StudentId,
                c.Student.StudentCode,
                c.Student.FirstName + " " + c.Student.LastName,
                c.Student.IsActive,
                c.Student.Program.Code,
                c.Student.Program.Name,
                c.CredentialNumber,
                c.IssuedAt,
                c.ExpiresAt,
                c.Status,
                c.ReplacedByCredentialId,
                c.ReplacedByCredential != null ? c.ReplacedByCredential.CredentialNumber : null,
                c.CreatedAt))
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => ToDto(r, utcNow)).ToList();
        return new PagedResponse<CredentialDto>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<CredentialDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;
        var row = await db.Credentials
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CredentialRow(
                c.Id,
                c.StudentId,
                c.Student.StudentCode,
                c.Student.FirstName + " " + c.Student.LastName,
                c.Student.IsActive,
                c.Student.Program.Code,
                c.Student.Program.Name,
                c.CredentialNumber,
                c.IssuedAt,
                c.ExpiresAt,
                c.Status,
                c.ReplacedByCredentialId,
                c.ReplacedByCredential != null ? c.ReplacedByCredential.CredentialNumber : null,
                c.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : ToDto(row, utcNow);
    }

    public async Task<IReadOnlyList<CredentialDto>?> ListByStudentAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var studentExists = await db.Students.AsNoTracking().AnyAsync(s => s.Id == studentId, cancellationToken);
        if (!studentExists)
        {
            return null;
        }

        var utcNow = DateTime.UtcNow;
        var rows = await db.Credentials
            .AsNoTracking()
            .Where(c => c.StudentId == studentId)
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.CredentialNumber)
            .Select(c => new CredentialRow(
                c.Id,
                c.StudentId,
                c.Student.StudentCode,
                c.Student.FirstName + " " + c.Student.LastName,
                c.Student.IsActive,
                c.Student.Program.Code,
                c.Student.Program.Name,
                c.CredentialNumber,
                c.IssuedAt,
                c.ExpiresAt,
                c.Status,
                c.ReplacedByCredentialId,
                c.ReplacedByCredential != null ? c.ReplacedByCredential.CredentialNumber : null,
                c.CreatedAt))
            .ToListAsync(cancellationToken);

        return rows.Select(r => ToDto(r, utcNow)).ToList();
    }

    public async Task<ServiceResult<CredentialDto>> IssueAsync(
        IssueCredentialRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var student = await db.Students
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);
        if (student is null)
        {
            return ServiceResult<CredentialDto>.NotFound("Student not found.");
        }

        if (!student.IsActive)
        {
            return ServiceResult<CredentialDto>.Conflict("Cannot issue a credential for an inactive student.");
        }

        var hasCurrent = await db.Credentials
            .AsNoTracking()
            .AnyAsync(
                c => c.StudentId == request.StudentId
                     && (c.Status == CredentialStatus.Active || c.Status == CredentialStatus.Suspended),
                cancellationToken);
        if (hasCurrent)
        {
            return ServiceResult<CredentialDto>.Conflict(
                "Student already has a current credential (Active or Suspended). Renew or revoke it first.");
        }

        var now = DateTime.UtcNow;
        var expiresAtResult = await ResolveExpiresAtAsync(now, request.ExpiresAt, cancellationToken);
        if (!expiresAtResult.IsSuccess)
        {
            return ServiceResult<CredentialDto>.Validation(expiresAtResult.ErrorMessage!);
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var credentialNumber = await GenerateNextCredentialNumberAsync(now.Year, cancellationToken);
            var credential = new Credential
            {
                Id = Guid.NewGuid(),
                StudentId = student.Id,
                CredentialNumber = credentialNumber,
                VerificationToken = GenerateVerificationToken(),
                IssuedAt = now,
                ExpiresAt = expiresAtResult.Value,
                Status = CredentialStatus.Active,
                CreatedAt = now
            };

            db.Credentials.Add(credential);
            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "CredentialIssued",
                EntityType = "Credential",
                EntityId = credential.Id,
                Timestamp = now,
                NewValues = JsonSerializer.Serialize(new
                {
                    credential.StudentId,
                    credential.CredentialNumber,
                    status = credential.Status.ToString(),
                    credential.IssuedAt,
                    credential.ExpiresAt
                })
            });

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                var created = await GetByIdAsync(credential.Id, cancellationToken);
                return ServiceResult<CredentialDto>.Ok(created!);
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex, "CredentialNumber") && attempt < 2)
            {
                db.ChangeTracker.Clear();
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex, "IX_Credentials_StudentId_Current")
                                               || IsUniqueConstraintViolation(ex, "StudentId"))
            {
                db.ChangeTracker.Clear();
                return ServiceResult<CredentialDto>.Conflict(
                    "Student already has a current credential (Active or Suspended).");
            }
        }

        return ServiceResult<CredentialDto>.Conflict("Could not generate a unique credential number. Please retry.");
    }

    public async Task<ServiceResult<CredentialDto>> RenewAsync(
        Guid id,
        RenewCredentialRequest? request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var previous = await db.Credentials
            .Include(c => c.Student)
            .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (previous is null)
        {
            return ServiceResult<CredentialDto>.NotFound("Credential not found.");
        }

        if (!previous.Student.IsActive)
        {
            return ServiceResult<CredentialDto>.Conflict("Cannot renew a credential for an inactive student.");
        }

        if (previous.Status == CredentialStatus.Suspended)
        {
            return ServiceResult<CredentialDto>.Conflict(
                "Suspended credentials cannot be renewed; an administrator must reactivate or revoke them first.");
        }

        if (previous.Status != CredentialStatus.Active)
        {
            return ServiceResult<CredentialDto>.Conflict(
                $"Only active (including expired) credentials can be renewed. Current status is {previous.Status}.");
        }

        var now = DateTime.UtcNow;
        var expiresAtResult = await ResolveExpiresAtAsync(now, request?.ExpiresAt, cancellationToken);
        if (!expiresAtResult.IsSuccess)
        {
            return ServiceResult<CredentialDto>.Validation(expiresAtResult.ErrorMessage!);
        }

        // Atomic transaction: supersede old credential first to free IX_Credentials_StudentId_Current,
        // insert the new Active credential, then link ReplacedByCredentialId and record audit.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var previousEffective = ComputeEffectiveStatus(previous.Status, previous.ExpiresAt, now);
        var previousNumber = previous.CredentialNumber;

        previous.Status = CredentialStatus.Superseded;
        await db.SaveChangesAsync(cancellationToken);

        var newNumber = await GenerateNextCredentialNumberAsync(now.Year, cancellationToken);
        var replacement = new Credential
        {
            Id = Guid.NewGuid(),
            StudentId = previous.StudentId,
            CredentialNumber = newNumber,
            VerificationToken = GenerateVerificationToken(),
            IssuedAt = now,
            ExpiresAt = expiresAtResult.Value,
            Status = CredentialStatus.Active,
            CreatedAt = now
        };

        db.Credentials.Add(replacement);
        await db.SaveChangesAsync(cancellationToken);

        previous.ReplacedByCredentialId = replacement.Id;
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "CredentialRenewed",
            EntityType = "Credential",
            EntityId = replacement.Id,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(new
            {
                replacedCredentialId = previous.Id,
                credentialNumber = previousNumber,
                effectiveStatus = previousEffective
            }),
            NewValues = JsonSerializer.Serialize(new
            {
                credentialId = replacement.Id,
                replacement.CredentialNumber,
                status = replacement.Status.ToString(),
                replacement.IssuedAt,
                replacement.ExpiresAt,
                previousCredentialStatus = CredentialStatus.Superseded.ToString()
            })
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var dto = await GetByIdAsync(replacement.Id, cancellationToken);
        return ServiceResult<CredentialDto>.Ok(dto!);
    }

    public async Task<ServiceResult<CredentialDto>> SuspendAsync(
        Guid id,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var credential = await db.Credentials.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (credential is null)
        {
            return ServiceResult<CredentialDto>.NotFound("Credential not found.");
        }

        if (credential.Status != CredentialStatus.Active)
        {
            return ServiceResult<CredentialDto>.Conflict(
                $"Only active credentials can be suspended. Current status is {credential.Status}.");
        }

        var now = DateTime.UtcNow;
        var previousStatus = credential.Status.ToString();
        credential.Status = CredentialStatus.Suspended;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "CredentialSuspended",
            EntityType = "Credential",
            EntityId = credential.Id,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(new { credential.CredentialNumber, status = previousStatus }),
            NewValues = JsonSerializer.Serialize(new { credential.CredentialNumber, status = credential.Status.ToString() })
        });

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<CredentialDto>.Ok((await GetByIdAsync(credential.Id, cancellationToken))!);
    }

    public async Task<ServiceResult<CredentialDto>> ReactivateAsync(
        Guid id,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var credential = await db.Credentials
            .Include(c => c.Student)
            .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (credential is null)
        {
            return ServiceResult<CredentialDto>.NotFound("Credential not found.");
        }

        if (credential.Status == CredentialStatus.Revoked)
        {
            return ServiceResult<CredentialDto>.Conflict("Revoked credentials cannot be reactivated.");
        }

        if (credential.Status != CredentialStatus.Suspended)
        {
            return ServiceResult<CredentialDto>.Conflict(
                $"Only suspended credentials can be reactivated. Current status is {credential.Status}.");
        }

        if (!credential.Student.IsActive)
        {
            return ServiceResult<CredentialDto>.Conflict("Cannot reactivate a credential for an inactive student.");
        }

        var now = DateTime.UtcNow;
        credential.Status = CredentialStatus.Active;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "CredentialReactivated",
            EntityType = "Credential",
            EntityId = credential.Id,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(new { credential.CredentialNumber, status = CredentialStatus.Suspended.ToString() }),
            NewValues = JsonSerializer.Serialize(new { credential.CredentialNumber, status = credential.Status.ToString() })
        });

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<CredentialDto>.Ok((await GetByIdAsync(credential.Id, cancellationToken))!);
    }

    public async Task<ServiceResult<CredentialDto>> RevokeAsync(
        Guid id,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var credential = await db.Credentials.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (credential is null)
        {
            return ServiceResult<CredentialDto>.NotFound("Credential not found.");
        }

        if (credential.Status is not (CredentialStatus.Active or CredentialStatus.Suspended))
        {
            return ServiceResult<CredentialDto>.Conflict(
                $"Only active or suspended credentials can be revoked. Current status is {credential.Status}.");
        }

        var now = DateTime.UtcNow;
        var previousStatus = credential.Status.ToString();
        credential.Status = CredentialStatus.Revoked;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "CredentialRevoked",
            EntityType = "Credential",
            EntityId = credential.Id,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(new { credential.CredentialNumber, status = previousStatus }),
            NewValues = JsonSerializer.Serialize(new { credential.CredentialNumber, status = credential.Status.ToString() })
        });

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<CredentialDto>.Ok((await GetByIdAsync(credential.Id, cancellationToken))!);
    }

    public Task<string?> GetVerificationTokenAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Credentials
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => c.VerificationToken)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<ServiceResult<DateTime>> ResolveExpiresAtAsync(
        DateTime utcNow,
        DateTime? requestedExpiresAt,
        CancellationToken cancellationToken)
    {
        if (requestedExpiresAt.HasValue)
        {
            var normalized = EnsureUtc(requestedExpiresAt.Value);
            if (normalized <= utcNow)
            {
                return ServiceResult<DateTime>.Validation("Expiration date must be in the future.");
            }
            return ServiceResult<DateTime>.Ok(normalized);
        }

        var validityMonths = await db.InstitutionSettings
            .AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => s.DefaultCredentialValidityMonths)
            .SingleOrDefaultAsync(cancellationToken);

        if (validityMonths <= 0)
        {
            validityMonths = DefaultValidityMonthsFallback;
        }

        return ServiceResult<DateTime>.Ok(utcNow.AddMonths(validityMonths));
    }

    private async Task<string> GenerateNextCredentialNumberAsync(int year, CancellationToken cancellationToken)
    {
        var prefix = $"CRD-{year}-";
        var latestNumber = await db.Credentials
            .AsNoTracking()
            .Where(c => c.CredentialNumber.StartsWith(prefix))
            .OrderByDescending(c => c.CredentialNumber.Length)
            .ThenByDescending(c => c.CredentialNumber)
            .Select(c => c.CredentialNumber)
            .FirstOrDefaultAsync(cancellationToken);

        var nextSequence = 1;
        if (!string.IsNullOrWhiteSpace(latestNumber)
            && int.TryParse(latestNumber[prefix.Length..], out var parsed))
        {
            nextSequence = parsed + 1;
        }

        return $"{prefix}{nextSequence:D4}";
    }

    private static string GenerateVerificationToken()
    {
        Span<byte> randomBytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(randomBytes);
        return Convert.ToBase64String(randomBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static IQueryable<Credential> ApplyEffectiveStatusFilter(
        IQueryable<Credential> query,
        string effectiveStatus,
        DateTime utcNow)
    {
        return effectiveStatus.ToLowerInvariant() switch
        {
            "active" => query.Where(c => c.Status == CredentialStatus.Active && c.ExpiresAt > utcNow),
            "expired" => query.Where(c => c.Status == CredentialStatus.Active && c.ExpiresAt <= utcNow),
            "suspended" => query.Where(c => c.Status == CredentialStatus.Suspended),
            "revoked" => query.Where(c => c.Status == CredentialStatus.Revoked),
            "superseded" => query.Where(c => c.Status == CredentialStatus.Superseded),
            _ => query
        };
    }

    private static string ComputeEffectiveStatus(CredentialStatus status, DateTime expiresAt, DateTime utcNow) =>
        status == CredentialStatus.Active && expiresAt <= utcNow
            ? "Expired"
            : status.ToString();

    private static CredentialDto ToDto(CredentialRow row, DateTime utcNow) =>
        new(
            row.Id,
            row.StudentId,
            row.StudentCode,
            row.StudentFullName,
            row.StudentIsActive,
            row.ProgramCode,
            row.ProgramName,
            row.CredentialNumber,
            row.IssuedAt,
            row.ExpiresAt,
            row.Status.ToString(),
            ComputeEffectiveStatus(row.Status, row.ExpiresAt, utcNow),
            row.ReplacedByCredentialId,
            row.ReplacedByCredentialNumber,
            row.CreatedAt);

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value
            : value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static bool IsUniqueConstraintViolation(DbUpdateException ex, string fragment) =>
        ex.InnerException?.Message.Contains(fragment, StringComparison.OrdinalIgnoreCase) == true;

    private sealed record CredentialRow(
        Guid Id,
        Guid StudentId,
        string StudentCode,
        string StudentFullName,
        bool StudentIsActive,
        string ProgramCode,
        string ProgramName,
        string CredentialNumber,
        DateTime IssuedAt,
        DateTime ExpiresAt,
        CredentialStatus Status,
        Guid? ReplacedByCredentialId,
        string? ReplacedByCredentialNumber,
        DateTime CreatedAt);
}
