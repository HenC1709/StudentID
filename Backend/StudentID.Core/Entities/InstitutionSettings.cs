namespace StudentID.Core.Entities;

public sealed class InstitutionSettings
{
    public int Id { get; set; } = 1;
    public required string InstitutionName { get; set; }
    public string? LogoPath { get; set; }
    public required string VerificationInstructions { get; set; }
    public int DefaultCredentialValidityMonths { get; set; } = 12;
    public DateTime UpdatedAt { get; set; }
}
