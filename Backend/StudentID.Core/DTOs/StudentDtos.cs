using System.ComponentModel.DataAnnotations;

namespace StudentID.Core.DTOs;

public sealed record StudentListItemDto(
    Guid Id,
    string StudentCode,
    string FirstName,
    string LastName,
    string DocumentNumber,
    string Email,
    string? Phone,
    bool HasPhoto,
    string? PhotoUrl,
    Guid ProgramId,
    string ProgramCode,
    string ProgramName,
    DateTime EnrollmentDate,
    bool IsActive,
    DateTime? DeactivatedAt,
    string CurrentCredentialStatus);

public sealed record StudentDetailDto(
    Guid Id,
    string StudentCode,
    string FirstName,
    string LastName,
    string DocumentNumber,
    string Email,
    string? Phone,
    bool HasPhoto,
    string? PhotoUrl,
    Guid ProgramId,
    string ProgramCode,
    string ProgramName,
    DateTime EnrollmentDate,
    bool IsActive,
    DateTime? DeactivatedAt,
    string CurrentCredentialStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateStudentRequest(
    [Required, MaxLength(100)] string FirstName,
    [Required, MaxLength(100)] string LastName,
    [Required, MaxLength(50)] string DocumentNumber,
    [Required, EmailAddress, MaxLength(254)] string Email,
    [MaxLength(30)] string? Phone,
    [Required] Guid ProgramId,
    [Required] DateTime EnrollmentDate);

public sealed record UpdateStudentRequest(
    [Required, MaxLength(100)] string FirstName,
    [Required, MaxLength(100)] string LastName,
    [Required, MaxLength(50)] string DocumentNumber,
    [Required, EmailAddress, MaxLength(254)] string Email,
    [MaxLength(30)] string? Phone,
    [Required] Guid ProgramId,
    [Required] DateTime EnrollmentDate);

public sealed record StudentQueryParameters(
    string? Search = null,
    Guid? ProgramId = null,
    string? CredentialStatus = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 20);

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record PhotoFileResult(
    Stream Stream,
    string ContentType);
