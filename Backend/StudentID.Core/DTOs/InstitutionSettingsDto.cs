using System.ComponentModel.DataAnnotations;

namespace StudentID.Core.DTOs;

public sealed record InstitutionSettingsDto(
    string InstitutionName,
    bool HasLogo,
    string? LogoUrl,
    string VerificationInstructions,
    int DefaultCredentialValidityMonths,
    DateTime UpdatedAt);

public sealed record InstitutionBrandingDto(
    string InstitutionName,
    bool HasLogo,
    string? LogoUrl,
    DateTime UpdatedAt);

public sealed record UpdateInstitutionSettingsRequest(
    [Required, MaxLength(200)] string InstitutionName,
    [Required, MaxLength(1000)] string VerificationInstructions,
    [Range(1, 120)] int DefaultCredentialValidityMonths);
