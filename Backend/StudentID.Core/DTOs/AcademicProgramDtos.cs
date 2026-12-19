using System.ComponentModel.DataAnnotations;

namespace StudentID.Core.DTOs;

public sealed record AcademicProgramDto(
    Guid Id,
    string Code,
    string Name,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateAcademicProgramRequest(
    [Required, MaxLength(32)] string Code,
    [Required, MaxLength(150)] string Name);

public sealed record UpdateAcademicProgramRequest(
    [Required, MaxLength(32)] string Code,
    [Required, MaxLength(150)] string Name,
    bool IsActive);
