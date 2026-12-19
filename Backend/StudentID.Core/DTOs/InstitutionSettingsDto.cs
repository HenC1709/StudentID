namespace StudentID.Core.DTOs;

public sealed record InstitutionSettingsDto(
    string InstitutionName,
    string? LogoPath,
    string VerificationInstructions,
    int DefaultCredentialValidityMonths,
    DateTime UpdatedAt);
