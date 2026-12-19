using StudentID.Core.Enums;

namespace StudentID.Core.Entities;

public sealed class Credential
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public required string CredentialNumber { get; set; }
    public required string VerificationToken { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public CredentialStatus Status { get; set; } = CredentialStatus.Active;
    public Guid? ReplacedByCredentialId { get; set; }
    public DateTime CreatedAt { get; set; }

    public Student Student { get; set; } = null!;
    public Credential? ReplacedByCredential { get; set; }
}
