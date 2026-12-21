using Microsoft.EntityFrameworkCore;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class AuditService(StudentDbContext db) : IAuditService
{
    public async Task<PagedResponse<AuditLogItemDto>> ListAsync(
        AuditQueryParameters query,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var joined =
            from log in db.AuditLogs.AsNoTracking()
            join actor in db.Users.AsNoTracking() on log.ActorUserId equals actor.Id into actorGroup
            from actor in actorGroup.DefaultIfEmpty()
            select new
            {
                log.Id,
                log.ActorUserId,
                ActorFullName = actor != null ? actor.FullName : null,
                ActorEmail = actor != null ? actor.Email : null,
                log.Action,
                log.EntityType,
                log.EntityId,
                log.Timestamp,
                log.PreviousValues,
                log.NewValues
            };

        // D-009: Registrar can ONLY view Student and Credential operational history,
        // NEVER CredentialVerified and NEVER User/Role/Program/Settings events.
        if (!isAdmin)
        {
            joined = joined.Where(x =>
                (x.EntityType == "Student" || x.EntityType == "Credential")
                && x.Action != "CredentialVerified");
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var action = query.Action.Trim();
            joined = joined.Where(x => x.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var entityType = query.EntityType.Trim();
            joined = joined.Where(x => x.EntityType == entityType);
        }

        if (!string.IsNullOrWhiteSpace(query.Actor))
        {
            var term = query.Actor.Trim().ToLowerInvariant();
            joined = joined.Where(x =>
                (x.ActorEmail != null && x.ActorEmail.ToLower().Contains(term))
                || (x.ActorFullName != null && x.ActorFullName.ToLower().Contains(term)));
        }

        if (query.From.HasValue)
        {
            var fromUtc = EnsureUtc(query.From.Value);
            joined = joined.Where(x => x.Timestamp >= fromUtc);
        }

        if (query.To.HasValue)
        {
            var toUtc = EnsureUtc(query.To.Value);
            joined = joined.Where(x => x.Timestamp <= toUtc);
        }

        var totalCount = await joined.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = await joined
            .OrderByDescending(x => x.Timestamp)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new AuditLogItemDto(
                x.Id,
                x.ActorUserId,
                x.ActorFullName,
                x.ActorEmail,
                x.Action,
                x.EntityType,
                x.EntityId,
                x.Timestamp,
                x.PreviousValues,
                x.NewValues))
            .ToListAsync(cancellationToken);

        return new PagedResponse<AuditLogItemDto>(items, page, pageSize, totalCount, totalPages);
    }

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value
            : value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
