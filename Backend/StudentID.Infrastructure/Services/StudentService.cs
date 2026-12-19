using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentID.Core.DTOs;
using StudentID.Core.Entities;
using StudentID.Core.Enums;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class StudentService(
    StudentDbContext db,
    IPhotoStorageService photoStorage) : IStudentService
{
    public async Task<PagedResponse<StudentListItemDto>> ListAsync(
        StudentQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var utcNow = DateTime.UtcNow;

        var studentsQuery = db.Students.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            studentsQuery = studentsQuery.Where(s =>
                s.StudentCode.ToLower().Contains(term)
                || s.FirstName.ToLower().Contains(term)
                || s.LastName.ToLower().Contains(term)
                || (s.FirstName + " " + s.LastName).ToLower().Contains(term)
                || s.DocumentNumber.ToLower().Contains(term)
                || s.Email.ToLower().Contains(term));
        }

        if (query.ProgramId.HasValue)
        {
            var programId = query.ProgramId.Value;
            studentsQuery = studentsQuery.Where(s => s.ProgramId == programId);
        }

        if (query.IsActive.HasValue)
        {
            var isActive = query.IsActive.Value;
            studentsQuery = studentsQuery.Where(s => s.IsActive == isActive);
        }

        if (!string.IsNullOrWhiteSpace(query.CredentialStatus))
        {
            studentsQuery = ApplyCredentialStatusFilter(studentsQuery, query.CredentialStatus.Trim(), utcNow);
        }

        var totalCount = await studentsQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        var rows = await studentsQuery
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.StudentCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.Id,
                s.StudentCode,
                s.FirstName,
                s.LastName,
                s.DocumentNumber,
                s.Email,
                s.Phone,
                s.PhotoPath,
                s.ProgramId,
                ProgramCode = s.Program.Code,
                ProgramName = s.Program.Name,
                s.EnrollmentDate,
                s.IsActive,
                s.DeactivatedAt,
                Credentials = s.Credentials.Select(c => new CredentialProjection(c.Status, c.ExpiresAt, c.CreatedAt)).ToList()
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r =>
        {
            var hasPhoto = !string.IsNullOrWhiteSpace(r.PhotoPath);
            return new StudentListItemDto(
                r.Id,
                r.StudentCode,
                r.FirstName,
                r.LastName,
                r.DocumentNumber,
                r.Email,
                r.Phone,
                hasPhoto,
                hasPhoto ? $"/api/students/{r.Id}/photo" : null,
                r.ProgramId,
                r.ProgramCode,
                r.ProgramName,
                r.EnrollmentDate,
                r.IsActive,
                r.DeactivatedAt,
                ResolveCurrentCredentialStatus(r.Credentials, utcNow));
        }).ToList();

        return new PagedResponse<StudentListItemDto>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<StudentDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;
        var row = await db.Students
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new
            {
                s.Id,
                s.StudentCode,
                s.FirstName,
                s.LastName,
                s.DocumentNumber,
                s.Email,
                s.Phone,
                s.PhotoPath,
                s.ProgramId,
                ProgramCode = s.Program.Code,
                ProgramName = s.Program.Name,
                s.EnrollmentDate,
                s.IsActive,
                s.DeactivatedAt,
                s.CreatedAt,
                s.UpdatedAt,
                Credentials = s.Credentials.Select(c => new CredentialProjection(c.Status, c.ExpiresAt, c.CreatedAt)).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var hasPhoto = !string.IsNullOrWhiteSpace(row.PhotoPath);
        return new StudentDetailDto(
            row.Id,
            row.StudentCode,
            row.FirstName,
            row.LastName,
            row.DocumentNumber,
            row.Email,
            row.Phone,
            hasPhoto,
            hasPhoto ? $"/api/students/{row.Id}/photo" : null,
            row.ProgramId,
            row.ProgramCode,
            row.ProgramName,
            row.EnrollmentDate,
            row.IsActive,
            row.DeactivatedAt,
            ResolveCurrentCredentialStatus(row.Credentials, utcNow),
            row.CreatedAt,
            row.UpdatedAt);
    }

    public async Task<ServiceResult<StudentDetailDto>> CreateAsync(
        CreateStudentRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        var documentNumber = request.DocumentNumber.Trim().ToUpperInvariant();
        var email = request.Email.Trim();
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

        if (string.IsNullOrWhiteSpace(firstName)
            || string.IsNullOrWhiteSpace(lastName)
            || string.IsNullOrWhiteSpace(documentNumber)
            || string.IsNullOrWhiteSpace(email))
        {
            return ServiceResult<StudentDetailDto>.Validation("Required student fields cannot be blank.");
        }

        var program = await db.AcademicPrograms
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == request.ProgramId, cancellationToken);
        if (program is null || !program.IsActive)
        {
            return ServiceResult<StudentDetailDto>.Validation("Selected academic program does not exist or is inactive.");
        }

        var duplicateDocument = await db.Students
            .AnyAsync(s => s.DocumentNumber == documentNumber, cancellationToken);
        if (duplicateDocument)
        {
            return ServiceResult<StudentDetailDto>.Conflict("A student with this document number already exists.");
        }

        var now = DateTime.UtcNow;
        var enrollmentUtc = EnsureUtc(request.EnrollmentDate);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var studentCode = await GenerateNextStudentCodeAsync(now.Year, cancellationToken);
            var student = new Student
            {
                Id = Guid.NewGuid(),
                StudentCode = studentCode,
                FirstName = firstName,
                LastName = lastName,
                DocumentNumber = documentNumber,
                Email = email,
                Phone = phone,
                ProgramId = program.Id,
                EnrollmentDate = enrollmentUtc,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.Students.Add(student);
            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "StudentCreated",
                EntityType = "Student",
                EntityId = student.Id,
                Timestamp = now,
                NewValues = JsonSerializer.Serialize(CreateAuditSnapshot(student, program.Code))
            });

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                var created = await GetByIdAsync(student.Id, cancellationToken);
                return ServiceResult<StudentDetailDto>.Ok(created!);
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex, "StudentCode") && attempt < 2)
            {
                db.ChangeTracker.Clear();
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex, "DocumentNumber"))
            {
                db.ChangeTracker.Clear();
                return ServiceResult<StudentDetailDto>.Conflict("A student with this document number already exists.");
            }
        }

        return ServiceResult<StudentDetailDto>.Conflict("Could not generate a unique student code. Please retry.");
    }

    public async Task<ServiceResult<StudentDetailDto>> UpdateAsync(
        Guid id,
        UpdateStudentRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var student = await db.Students
            .Include(s => s.Program)
            .SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("Student not found.");
        }

        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        var documentNumber = request.DocumentNumber.Trim().ToUpperInvariant();
        var email = request.Email.Trim();
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

        if (string.IsNullOrWhiteSpace(firstName)
            || string.IsNullOrWhiteSpace(lastName)
            || string.IsNullOrWhiteSpace(documentNumber)
            || string.IsNullOrWhiteSpace(email))
        {
            return ServiceResult<StudentDetailDto>.Validation("Required student fields cannot be blank.");
        }

        var targetProgram = await db.AcademicPrograms
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == request.ProgramId, cancellationToken);
        if (targetProgram is null || (targetProgram.Id != student.ProgramId && !targetProgram.IsActive))
        {
            return ServiceResult<StudentDetailDto>.Validation("Selected academic program does not exist or is inactive.");
        }

        var duplicateDocument = await db.Students
            .AnyAsync(s => s.Id != id && s.DocumentNumber == documentNumber, cancellationToken);
        if (duplicateDocument)
        {
            return ServiceResult<StudentDetailDto>.Conflict("A student with this document number already exists.");
        }

        var previousSnapshot = CreateAuditSnapshot(student, student.Program.Code);
        var now = DateTime.UtcNow;

        student.FirstName = firstName;
        student.LastName = lastName;
        student.DocumentNumber = documentNumber;
        student.Email = email;
        student.Phone = phone;
        student.ProgramId = targetProgram.Id;
        student.EnrollmentDate = EnsureUtc(request.EnrollmentDate);
        student.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "StudentUpdated",
            EntityType = "Student",
            EntityId = student.Id,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(previousSnapshot),
            NewValues = JsonSerializer.Serialize(CreateAuditSnapshot(student, targetProgram.Code))
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex, "DocumentNumber"))
        {
            return ServiceResult<StudentDetailDto>.Conflict("A student with this document number already exists.");
        }

        var updated = await GetByIdAsync(student.Id, cancellationToken);
        return ServiceResult<StudentDetailDto>.Ok(updated!);
    }

    public async Task<ServiceResult<StudentDetailDto>> DeactivateAsync(
        Guid id,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("Student not found.");
        }

        if (!student.IsActive)
        {
            return ServiceResult<StudentDetailDto>.Conflict("Student is already deactivated.");
        }

        var now = DateTime.UtcNow;
        var previous = new { student.IsActive, student.DeactivatedAt };

        student.IsActive = false;
        student.DeactivatedAt = now;
        student.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "StudentDeactivated",
            EntityType = "Student",
            EntityId = student.Id,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(previous),
            NewValues = JsonSerializer.Serialize(new { student.IsActive, student.DeactivatedAt })
        });

        await db.SaveChangesAsync(cancellationToken);

        var updated = await GetByIdAsync(student.Id, cancellationToken);
        return ServiceResult<StudentDetailDto>.Ok(updated!);
    }

    public async Task<ServiceResult<StudentDetailDto>> UploadPhotoAsync(
        Guid id,
        Stream content,
        long contentLength,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("Student not found.");
        }

        var saved = await photoStorage.SaveAsync(content, contentLength, cancellationToken);
        if (!saved.IsSuccess || saved.Value is null)
        {
            return ServiceResult<StudentDetailDto>.Validation(saved.ErrorMessage ?? "Invalid photo upload.");
        }

        var previousPhotoPath = student.PhotoPath;
        var now = DateTime.UtcNow;
        student.PhotoPath = saved.Value;
        student.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "StudentUpdated",
            EntityType = "Student",
            EntityId = student.Id,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(new { hasPhoto = !string.IsNullOrWhiteSpace(previousPhotoPath) }),
            NewValues = JsonSerializer.Serialize(new { hasPhoto = true })
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            photoStorage.DeleteIfExists(saved.Value);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousPhotoPath))
        {
            photoStorage.DeleteIfExists(previousPhotoPath);
        }

        var updated = await GetByIdAsync(student.Id, cancellationToken);
        return ServiceResult<StudentDetailDto>.Ok(updated!);
    }

    public async Task<PhotoFileResult?> GetPhotoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var photoPath = await db.Students
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => s.PhotoPath)
            .SingleOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(photoPath)
            ? null
            : photoStorage.OpenRead(photoPath);
    }

    private async Task<string> GenerateNextStudentCodeAsync(int year, CancellationToken cancellationToken)
    {
        var prefix = $"STU-{year}-";
        var latestCode = await db.Students
            .AsNoTracking()
            .Where(s => s.StudentCode.StartsWith(prefix))
            .OrderByDescending(s => s.StudentCode.Length)
            .ThenByDescending(s => s.StudentCode)
            .Select(s => s.StudentCode)
            .FirstOrDefaultAsync(cancellationToken);

        var nextSequence = 1;
        if (!string.IsNullOrWhiteSpace(latestCode)
            && int.TryParse(latestCode[prefix.Length..], out var parsed))
        {
            nextSequence = parsed + 1;
        }

        return $"{prefix}{nextSequence:D4}";
    }

    private static IQueryable<Student> ApplyCredentialStatusFilter(
        IQueryable<Student> query,
        string credentialStatus,
        DateTime utcNow)
    {
        return credentialStatus.ToLowerInvariant() switch
        {
            "active" => query.Where(s =>
                s.Credentials.Any(c => c.Status == CredentialStatus.Active && c.ExpiresAt > utcNow)),
            "expired" => query.Where(s =>
                s.Credentials.Any(c => c.Status == CredentialStatus.Active && c.ExpiresAt <= utcNow)),
            "suspended" => query.Where(s =>
                s.Credentials.Any(c => c.Status == CredentialStatus.Suspended)),
            "revoked" => query.Where(s =>
                !s.Credentials.Any(c => c.Status == CredentialStatus.Active || c.Status == CredentialStatus.Suspended)
                && s.Credentials.Any(c => c.Status == CredentialStatus.Revoked)),
            "none" => query.Where(s =>
                !s.Credentials.Any(c => c.Status != CredentialStatus.Superseded)),
            _ => query
        };
    }

    private static string ResolveCurrentCredentialStatus(
        IReadOnlyList<CredentialProjection> credentials,
        DateTime utcNow)
    {
        var current = credentials.FirstOrDefault(c =>
            c.Status == CredentialStatus.Active || c.Status == CredentialStatus.Suspended);
        if (current is not null)
        {
            if (current.Status == CredentialStatus.Suspended)
            {
                return "Suspended";
            }

            return current.ExpiresAt <= utcNow ? "Expired" : "Active";
        }

        var latestNonSuperseded = credentials
            .Where(c => c.Status != CredentialStatus.Superseded)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefault();

        return latestNonSuperseded is null ? "None" : latestNonSuperseded.Status.ToString();
    }

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value
            : value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static bool IsUniqueConstraintViolation(DbUpdateException ex, string columnName) =>
        ex.InnerException?.Message.Contains(columnName, StringComparison.OrdinalIgnoreCase) == true;

    private static object CreateAuditSnapshot(Student student, string programCode) =>
        new
        {
            student.StudentCode,
            student.FirstName,
            student.LastName,
            student.DocumentNumber,
            student.Email,
            student.Phone,
            programCode,
            student.EnrollmentDate,
            student.IsActive
        };

    private sealed record CredentialProjection(CredentialStatus Status, DateTime ExpiresAt, DateTime CreatedAt);
}
