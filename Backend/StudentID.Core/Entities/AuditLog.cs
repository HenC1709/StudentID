namespace StudentID.Core.Entities;

public sealed class AuditLog
{
    public Guid Id { get; set; }
    public string? ActorUserId { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public Guid? EntityId { get; set; }
    public DateTime Timestamp { get; set; }
    public string? PreviousValues { get; set; }
    public string? NewValues { get; set; }
}
