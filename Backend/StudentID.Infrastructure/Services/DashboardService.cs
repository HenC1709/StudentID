using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentID.Core.DTOs;
using StudentID.Core.Enums;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class DashboardService(StudentDbContext db) : IDashboardService
{
    private static readonly string[] CredentialLifecycleActions =
    [
        "CredentialIssued",
        "CredentialRenewed",
        "CredentialSuspended",
        "CredentialReactivated",
        "CredentialRevoked"
    ];

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;

        var totalStudents = await db.Students.AsNoTracking().CountAsync(cancellationToken);
        var activeStudents = await db.Students.AsNoTracking().CountAsync(s => s.IsActive, cancellationToken);

        // D-013: count ONLY each student's current credential (IX_Credentials_StudentId_Current
        // guarantees at most one Active or Suspended credential per student; Superseded and Revoked are excluded).
        var activeCredentials = await db.Credentials
            .AsNoTracking()
            .CountAsync(c => c.Status == CredentialStatus.Active && c.ExpiresAt > utcNow, cancellationToken);

        var expiredCredentials = await db.Credentials
            .AsNoTracking()
            .CountAsync(c => c.Status == CredentialStatus.Active && c.ExpiresAt <= utcNow, cancellationToken);

        var suspendedCredentials = await db.Credentials
            .AsNoTracking()
            .CountAsync(c => c.Status == CredentialStatus.Suspended, cancellationToken);

        var recentStudents = await db.Students
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.StudentCode)
            .Take(5)
            .Select(s => new RecentStudentDto(
                s.Id,
                s.StudentCode,
                s.FirstName + " " + s.LastName,
                s.Program.Code,
                s.Program.Name,
                s.EnrollmentDate,
                s.IsActive,
                s.CreatedAt))
            .ToListAsync(cancellationToken);

        var rawActivity = await (
            from log in db.AuditLogs.AsNoTracking()
            join actor in db.Users.AsNoTracking() on log.ActorUserId equals actor.Id into actorGroup
            from actor in actorGroup.DefaultIfEmpty()
            where log.EntityType == "Credential" && CredentialLifecycleActions.Contains(log.Action)
            orderby log.Timestamp descending
            select new
            {
                log.Id,
                log.Action,
                log.EntityId,
                log.NewValues,
                log.Timestamp,
                ActorFullName = actor != null ? actor.FullName : null,
                ActorEmail = actor != null ? actor.Email : null
            })
            .Take(10)
            .ToListAsync(cancellationToken);

        var recentActivity = rawActivity
            .Select(item => new RecentCredentialActivityDto(
                item.Id,
                item.Action,
                item.EntityId,
                TryExtractCredentialNumber(item.NewValues),
                item.ActorFullName,
                item.ActorEmail,
                item.Timestamp))
            .ToList();

        var programDistribution = await db.AcademicPrograms
            .AsNoTracking()
            .OrderByDescending(p => p.Students.Count)
            .ThenBy(p => p.Name)
            .Select(p => new ProgramDistributionDto(
                p.Id,
                p.Code,
                p.Name,
                p.Students.Count))
            .ToListAsync(cancellationToken);

        return new DashboardSummaryDto(
            totalStudents,
            activeStudents,
            activeCredentials,
            expiredCredentials,
            suspendedCredentials,
            recentStudents,
            recentActivity,
            programDistribution);
    }

    private static string? TryExtractCredentialNumber(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (string.Equals(prop.Name, "credentialNumber", StringComparison.OrdinalIgnoreCase)
                    && prop.Value.ValueKind == JsonValueKind.String)
                {
                    return prop.Value.GetString();
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
