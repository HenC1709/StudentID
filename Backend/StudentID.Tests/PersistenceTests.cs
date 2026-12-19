using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudentID.Core.Entities;
using StudentID.Core.Enums;
using StudentID.Infrastructure.Identity;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Tests;

public sealed class PersistenceTests : IDisposable
{
    private readonly string _databasePath;
    private readonly DbContextOptions<StudentDbContext> _options;

    public PersistenceTests()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentid-test-{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options;

        using var db = new StudentDbContext(_options);
        db.Database.Migrate();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _databasePath + suffix;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task InitialMigration_SeedsSingleInstitutionSettingsRow_AndEnforcesConstraints()
    {
        await using var db = new StudentDbContext(_options);

        var settings = await db.InstitutionSettings.SingleAsync();
        Assert.Equal(1, settings.Id);
        Assert.Equal("Northbridge Institute", settings.InstitutionName);
        Assert.Equal(12, settings.DefaultCredentialValidityMonths);
        Assert.Equal(DateTimeKind.Utc, settings.UpdatedAt.Kind);

        db.InstitutionSettings.Add(new InstitutionSettings
        {
            Id = 2,
            InstitutionName = "Other",
            VerificationInstructions = "Other",
            DefaultCredentialValidityMonths = 12,
            UpdatedAt = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        settings = await db.InstitutionSettings.SingleAsync();
        settings.DefaultCredentialValidityMonths = 0;
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Student_EnforcesUniqueCodeAndDocument_AndAllowsDuplicateEmail()
    {
        var program = CreateProgram("CS-101");
        await using var db = new StudentDbContext(_options);
        db.AcademicPrograms.Add(program);
        db.Students.Add(CreateStudent(program.Id, "STU-2026-0001", "DOC-1001", "shared@northbridge.edu"));
        await db.SaveChangesAsync();

        // Duplicate Email is allowed (D-008)
        db.Students.Add(CreateStudent(program.Id, "STU-2026-0002", "DOC-1002", "shared@northbridge.edu"));
        await db.SaveChangesAsync();

        // Duplicate StudentCode is rejected
        db.Students.Add(CreateStudent(program.Id, "STU-2026-0001", "DOC-1003", "other@northbridge.edu"));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        // Duplicate DocumentNumber is rejected
        db.Students.Add(CreateStudent(program.Id, "STU-2026-0003", "DOC-1001", "another@northbridge.edu"));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Student_ProgramForeignKeyRestrict_RejectsOrphanAndDelete()
    {
        await using var db = new StudentDbContext(_options);

        db.Students.Add(CreateStudent(Guid.NewGuid(), "STU-2026-0010", "DOC-2001", "orphan@northbridge.edu"));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        var program = CreateProgram("ENG-101");
        db.AcademicPrograms.Add(program);
        db.Students.Add(CreateStudent(program.Id, "STU-2026-0011", "DOC-2002", "valid@northbridge.edu"));
        await db.SaveChangesAsync();

        // Clear tracker so the DELETE reaches SQLite and verifies ON DELETE RESTRICT at the DB layer.
        db.ChangeTracker.Clear();
        var detachedProgram = await db.AcademicPrograms.SingleAsync(p => p.Id == program.Id);
        db.AcademicPrograms.Remove(detachedProgram);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Credential_FilteredUniqueIndex_AllowsOnlyOneActiveOrSuspendedPerStudent()
    {
        var program = CreateProgram("MATH-101");
        var student = CreateStudent(program.Id, "STU-2026-0020", "DOC-3001", "math@northbridge.edu");

        await using var db = new StudentDbContext(_options);
        db.AcademicPrograms.Add(program);
        db.Students.Add(student);

        var first = CreateCredential(student.Id, "CRD-2026-0001", "tok-0001", CredentialStatus.Active);
        db.Credentials.Add(first);
        await db.SaveChangesAsync();

        // Second Active rejected
        db.Credentials.Add(CreateCredential(student.Id, "CRD-2026-0002", "tok-0002", CredentialStatus.Active));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        // Suspended while an Active exists rejected
        db.Credentials.Add(CreateCredential(student.Id, "CRD-2026-0003", "tok-0003", CredentialStatus.Suspended));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        // Revoked history is allowed alongside an Active credential
        db.Credentials.Add(CreateCredential(student.Id, "CRD-2026-0004", "tok-0004", CredentialStatus.Revoked));
        await db.SaveChangesAsync();

        // Renewal workflow: mark previous as Superseded pointing to the new Active credential
        var replacement = CreateCredential(student.Id, "CRD-2026-0005", "tok-0005", CredentialStatus.Active);
        var trackedFirst = await db.Credentials.SingleAsync(c => c.Id == first.Id);
        trackedFirst.Status = CredentialStatus.Superseded;
        db.Credentials.Add(replacement);
        await db.SaveChangesAsync();

        trackedFirst.ReplacedByCredentialId = replacement.Id;
        await db.SaveChangesAsync();

        var reloadedFirst = await db.Credentials.AsNoTracking().SingleAsync(c => c.Id == first.Id);
        Assert.Equal(CredentialStatus.Superseded, reloadedFirst.Status);
        Assert.Equal(replacement.Id, reloadedFirst.ReplacedByCredentialId);
    }

    [Fact]
    public async Task Credential_CheckConstraints_RejectInvalidDatesSelfReplacementAndUnknownStatus()
    {
        var program = CreateProgram("BIO-101");
        var student = CreateStudent(program.Id, "STU-2026-0030", "DOC-4001", "bio@northbridge.edu");

        await using var db = new StudentDbContext(_options);
        db.AcademicPrograms.Add(program);
        db.Students.Add(student);
        await db.SaveChangesAsync();

        // ExpiresAt <= IssuedAt rejected
        var now = DateTime.UtcNow;
        var invalidDates = new Credential
        {
            Id = Guid.NewGuid(),
            StudentId = student.Id,
            CredentialNumber = "CRD-2026-0010",
            VerificationToken = "tok-0010",
            IssuedAt = now,
            ExpiresAt = now,
            Status = CredentialStatus.Active,
            CreatedAt = now
        };
        db.Credentials.Add(invalidDates);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        // Self-replacement rejected
        var selfId = Guid.NewGuid();
        var selfReplaced = CreateCredential(student.Id, "CRD-2026-0011", "tok-0011", CredentialStatus.Superseded);
        selfReplaced.Id = selfId;
        selfReplaced.ReplacedByCredentialId = selfId;
        db.Credentials.Add(selfReplaced);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        // Unknown Status string rejected at SQLite level
        await Assert.ThrowsAsync<SqliteException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Credentials" ("Id", "StudentId", "CredentialNumber", "VerificationToken", "IssuedAt", "ExpiresAt", "Status", "CreatedAt")
                VALUES ({Guid.NewGuid()}, {student.Id}, {"CRD-2026-0012"}, {"tok-0012"}, {now}, {now.AddDays(30)}, {"Expired"}, {now})
                """));
    }

    [Fact]
    public async Task Credential_UniqueConstraints_RejectDuplicateNumberAndToken()
    {
        var program = CreateProgram("PHY-101");
        var student = CreateStudent(program.Id, "STU-2026-0040", "DOC-5001", "phy@northbridge.edu");

        await using var db = new StudentDbContext(_options);
        db.AcademicPrograms.Add(program);
        db.Students.Add(student);
        db.Credentials.Add(CreateCredential(student.Id, "CRD-2026-0020", "tok-0020", CredentialStatus.Revoked));
        await db.SaveChangesAsync();

        db.Credentials.Add(CreateCredential(student.Id, "CRD-2026-0020", "tok-0021", CredentialStatus.Revoked));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        db.Credentials.Add(CreateCredential(student.Id, "CRD-2026-0021", "tok-0020", CredentialStatus.Revoked));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task AuditLog_AllowsNullAndValidActorUserId_EnforcesForeignKeyRestrict()
    {
        await using var db = new StudentDbContext(_options);

        var actor = CreateUser("audit-actor@northbridge.edu");
        db.Users.Add(actor);
        await db.SaveChangesAsync();

        var systemLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = null,
            Action = "SystemInitialized",
            EntityType = "InstitutionSettings",
            EntityId = null,
            Timestamp = DateTime.UtcNow
        };
        var userLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actor.Id,
            Action = "StudentCreated",
            EntityType = "Student",
            EntityId = Guid.NewGuid(),
            Timestamp = DateTime.UtcNow,
            NewValues = "{\"studentCode\":\"STU-2026-0099\"}"
        };

        db.AuditLogs.AddRange(systemLog, userLog);
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.AuditLogs.CountAsync());

        // Non-existent ActorUserId is rejected by FK
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = "missing-user-id",
            Action = "StudentCreated",
            EntityType = "Student",
            Timestamp = DateTime.UtcNow
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        // Deleting a user who has AuditLogs is rejected (ON DELETE RESTRICT)
        var loadedActor = await db.Users.SingleAsync(u => u.Id == actor.Id);
        db.Users.Remove(loadedActor);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Data_PersistsAcrossDbContextRestart_WithUtcTimestamps()
    {
        var actor = CreateUser("seed-actor@northbridge.edu");
        var program = CreateProgram("ART-101");
        var student = CreateStudent(program.Id, "STU-2026-0050", "DOC-6001", "art@northbridge.edu");
        student.IsActive = false;
        student.DeactivatedAt = new DateTime(2026, 6, 15, 14, 30, 0, DateTimeKind.Utc);
        var credential = CreateCredential(student.Id, "CRD-2026-0050", "tok-0050", CredentialStatus.Active);
        var audit = new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actor.Id,
            Action = "StudentDeactivated",
            EntityType = "Student",
            EntityId = student.Id,
            Timestamp = new DateTime(2026, 6, 15, 14, 30, 0, DateTimeKind.Utc),
            PreviousValues = "{\"isActive\":true}",
            NewValues = "{\"isActive\":false}"
        };

        await using (var writeDb = new StudentDbContext(_options))
        {
            writeDb.Users.Add(actor);
            writeDb.AcademicPrograms.Add(program);
            writeDb.Students.Add(student);
            writeDb.Credentials.Add(credential);
            writeDb.AuditLogs.Add(audit);
            await writeDb.SaveChangesAsync();
        }

        // Simulate process/context restart by clearing SQLite pools and creating a fresh context instance.
        SqliteConnection.ClearAllPools();

        await using var readDb = new StudentDbContext(_options);
        var loadedStudent = await readDb.Students
            .Include(s => s.Program)
            .Include(s => s.Credentials)
            .SingleAsync(s => s.Id == student.Id);
        var loadedAudit = await readDb.AuditLogs.SingleAsync(a => a.Id == audit.Id);

        Assert.Equal("ART-101", loadedStudent.Program.Code);
        Assert.False(loadedStudent.IsActive);
        Assert.Equal(new DateTime(2026, 6, 15, 14, 30, 0, DateTimeKind.Utc), loadedStudent.DeactivatedAt);
        Assert.Equal(DateTimeKind.Utc, loadedStudent.DeactivatedAt?.Kind);
        Assert.Equal(DateTimeKind.Utc, loadedStudent.CreatedAt.Kind);
        Assert.Single(loadedStudent.Credentials);
        Assert.Equal("CRD-2026-0050", loadedStudent.Credentials.Single().CredentialNumber);
        Assert.Equal(DateTimeKind.Utc, loadedStudent.Credentials.Single().IssuedAt.Kind);
        Assert.Equal("StudentDeactivated", loadedAudit.Action);
        Assert.Equal(DateTimeKind.Utc, loadedAudit.Timestamp.Kind);
    }

    private static ApplicationUser CreateUser(string email) =>
        new()
        {
            Id = Guid.NewGuid().ToString(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            FullName = "Test Actor",
            IsActive = true,
            CreatedAt = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc)
        };

    private static AcademicProgram CreateProgram(string code)
    {
        var now = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        return new AcademicProgram
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = $"Program {code}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private static Student CreateStudent(Guid programId, string studentCode, string documentNumber, string email)
    {
        var now = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);
        return new Student
        {
            Id = Guid.NewGuid(),
            StudentCode = studentCode,
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = documentNumber,
            Email = email,
            ProgramId = programId,
            EnrollmentDate = now,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private static Credential CreateCredential(Guid studentId, string number, string token, CredentialStatus status)
    {
        var issued = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc);
        return new Credential
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            CredentialNumber = number,
            VerificationToken = token,
            IssuedAt = issued,
            ExpiresAt = issued.AddYears(1),
            Status = status,
            CreatedAt = issued
        };
    }
}
