namespace StudentID.Core.DTOs;

public sealed record RecentStudentDto(
    Guid Id,
    string StudentCode,
    string FullName,
    string ProgramCode,
    string ProgramName,
    DateTime EnrollmentDate,
    bool IsActive,
    DateTime CreatedAt);

public sealed record RecentCredentialActivityDto(
    Guid AuditId,
    string Action,
    Guid? CredentialId,
    string? CredentialNumber,
    string? ActorFullName,
    string? ActorEmail,
    DateTime Timestamp);

public sealed record ProgramDistributionDto(
    Guid ProgramId,
    string ProgramCode,
    string ProgramName,
    int StudentCount);

public sealed record DashboardSummaryDto(
    int TotalStudents,
    int ActiveStudents,
    int ActiveCredentials,
    int ExpiredCredentials,
    int SuspendedCredentials,
    IReadOnlyList<RecentStudentDto> RecentStudents,
    IReadOnlyList<RecentCredentialActivityDto> RecentCredentialActivity,
    IReadOnlyList<ProgramDistributionDto> ProgramDistribution);
