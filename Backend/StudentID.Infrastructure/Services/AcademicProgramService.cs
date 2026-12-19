using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentID.Core.DTOs;
using StudentID.Core.Entities;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class AcademicProgramService(StudentDbContext db) : IAcademicProgramService
{
    public async Task<IReadOnlyList<AcademicProgramDto>> ListAsync(
        bool activeOnly,
        CancellationToken cancellationToken = default)
    {
        var query = db.AcademicPrograms.AsNoTracking();
        if (activeOnly)
        {
            query = query.Where(p => p.IsActive);
        }

        return await query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Code)
            .Select(p => new AcademicProgramDto(
                p.Id,
                p.Code,
                p.Name,
                p.IsActive,
                p.CreatedAt,
                p.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceResult<AcademicProgramDto>> CreateAsync(
        CreateAcademicProgramRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<AcademicProgramDto>.Validation("Program code and name are required.");
        }

        var exists = await db.AcademicPrograms.AnyAsync(p => p.Code == code, cancellationToken);
        if (exists)
        {
            return ServiceResult<AcademicProgramDto>.Conflict($"Academic program code '{code}' already exists.");
        }

        var now = DateTime.UtcNow;
        var program = new AcademicProgram
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = name,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.AcademicPrograms.Add(program);
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "ProgramCreated",
            EntityType = "AcademicProgram",
            EntityId = program.Id,
            Timestamp = now,
            NewValues = JsonSerializer.Serialize(new { program.Code, program.Name, program.IsActive })
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<AcademicProgramDto>.Conflict($"Academic program code '{code}' already exists.");
        }

        return ServiceResult<AcademicProgramDto>.Ok(ToDto(program));
    }

    public async Task<ServiceResult<AcademicProgramDto>> UpdateAsync(
        Guid id,
        UpdateAcademicProgramRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var program = await db.AcademicPrograms.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (program is null)
        {
            return ServiceResult<AcademicProgramDto>.NotFound("Academic program not found.");
        }

        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<AcademicProgramDto>.Validation("Program code and name are required.");
        }

        var duplicateCode = await db.AcademicPrograms
            .AnyAsync(p => p.Id != id && p.Code == code, cancellationToken);
        if (duplicateCode)
        {
            return ServiceResult<AcademicProgramDto>.Conflict($"Academic program code '{code}' already exists.");
        }

        var previous = new { program.Code, program.Name, program.IsActive };
        var now = DateTime.UtcNow;
        program.Code = code;
        program.Name = name;
        program.IsActive = request.IsActive;
        program.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "ProgramUpdated",
            EntityType = "AcademicProgram",
            EntityId = program.Id,
            Timestamp = now,
            PreviousValues = JsonSerializer.Serialize(previous),
            NewValues = JsonSerializer.Serialize(new { program.Code, program.Name, program.IsActive })
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<AcademicProgramDto>.Conflict($"Academic program code '{code}' already exists.");
        }

        return ServiceResult<AcademicProgramDto>.Ok(ToDto(program));
    }

    private static AcademicProgramDto ToDto(AcademicProgram program) =>
        new(program.Id, program.Code, program.Name, program.IsActive, program.CreatedAt, program.UpdatedAt);
}
