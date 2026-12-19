namespace StudentID.Core.Entities;

public sealed class Student
{
    public Guid Id { get; set; }
    public required string StudentCode { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string DocumentNumber { get; set; }
    public required string Email { get; set; }
    public string? Phone { get; set; }
    public string? PhotoPath { get; set; }
    public Guid ProgramId { get; set; }
    public DateTime EnrollmentDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? DeactivatedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public AcademicProgram Program { get; set; } = null!;
    public ICollection<Credential> Credentials { get; set; } = [];
}
