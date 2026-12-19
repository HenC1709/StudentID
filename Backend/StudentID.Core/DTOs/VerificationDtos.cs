namespace StudentID.Core.DTOs;

public sealed record VerifiedCredentialDto(
    string FirstName,
    string LastName,
    string StudentCode,
    string InstitutionName,
    string ProgramName,
    string CredentialNumber,
    string Status,
    DateTime ExpiresAt,
    bool HasPhoto,
    string? PhotoUrl);

public sealed record VerificationResponse(
    string Outcome,
    bool IsValid,
    DateTime CheckedAt,
    VerifiedCredentialDto? Credential);

public enum VerificationCallStatus
{
    Ok,
    MalformedInput,
    RateLimited
}

public sealed record VerificationResult(
    VerificationCallStatus CallStatus,
    VerificationResponse? Response = null,
    string? ErrorMessage = null,
    int? RetryAfterSeconds = null);
