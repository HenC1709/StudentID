using System.ComponentModel.DataAnnotations;

namespace StudentID.Core.DTOs;

public sealed record CredentialDto(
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
    string Status,
    string EffectiveStatus,
    Guid? ReplacedByCredentialId,
    string? ReplacedByCredentialNumber,
    DateTime CreatedAt);

public sealed record IssueCredentialRequest(
    [Required] Guid StudentId,
    DateTime? ExpiresAt = null);

public sealed record RenewCredentialRequest(
    DateTime? ExpiresAt = null);

public sealed record CredentialQueryParameters(
    string? Search = null,
    string? EffectiveStatus = null,
    bool CurrentOnly = false,
    int Page = 1,
    int PageSize = 20);
