namespace StudentID.Core.DTOs;

public sealed record AuditLogItemDto(
    Guid Id,
    string? ActorUserId,
    string? ActorFullName,
    string? ActorEmail,
    string Action,
    string EntityType,
    Guid? EntityId,
    DateTime Timestamp,
    string? PreviousValues,
    string? NewValues);

public sealed record AuditQueryParameters(
    string? Action = null,
    string? EntityType = null,
    string? Actor = null,
    DateTime? From = null,
    DateTime? To = null,
    int Page = 1,
    int PageSize = 25);
