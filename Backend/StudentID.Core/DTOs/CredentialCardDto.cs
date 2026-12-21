namespace StudentID.Core.DTOs;

public sealed record CredentialCardDto(
    Guid CredentialId,
    Guid StudentId,
    string InstitutionName,
    bool HasInstitutionLogo,
    string? InstitutionLogoUrl,
    string VerificationInstructions,
    string StudentFirstName,
    string StudentLastName,
    string StudentCode,
    string ProgramCode,
    string ProgramName,
    bool HasPhoto,
    string? StudentPhotoUrl,
    string CredentialNumber,
    DateTime IssuedAt,
    DateTime ExpiresAt,
    string Status,
    string EffectiveStatus,
    string QrCodeUrl,
    string PdfDownloadUrl,
    double CardWidthMm,
    double CardHeightMm);

public sealed record PdfFileResult(
    byte[] Bytes,
    string FileName);
