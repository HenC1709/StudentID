using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudentID.Core.Entities;
using StudentID.Infrastructure.Identity;

namespace StudentID.Infrastructure.Persistence;

public sealed class StudentDbContext(DbContextOptions<StudentDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<AcademicProgram> AcademicPrograms => Set<AcademicProgram>();
    public DbSet<InstitutionSettings> InstitutionSettings => Set<InstitutionSettings>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Credential> Credentials => Set<Credential>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureApplicationUser(modelBuilder);
        ConfigureAcademicProgram(modelBuilder);
        ConfigureInstitutionSettings(modelBuilder);
        ConfigureStudent(modelBuilder);
        ConfigureCredential(modelBuilder);
        ConfigureAuditLog(modelBuilder);
        ApplyUtcDateTimeConverters(modelBuilder);
    }

    private static void ConfigureApplicationUser(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ApplicationUser>();
        entity.Property(u => u.FullName).HasMaxLength(150).IsRequired();
        entity.Property(u => u.IsActive).HasDefaultValue(true);
        entity.HasIndex(u => u.IsActive);
    }

    private static void ConfigureAcademicProgram(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<AcademicProgram>();
        entity.HasKey(p => p.Id);
        entity.Property(p => p.Code).HasMaxLength(32).IsRequired();
        entity.Property(p => p.Name).HasMaxLength(150).IsRequired();
        entity.Property(p => p.IsActive).HasDefaultValue(true);
        entity.HasIndex(p => p.Code).IsUnique();
    }

    private static void ConfigureInstitutionSettings(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<InstitutionSettings>();
        entity.HasKey(s => s.Id);
        entity.Property(s => s.Id).ValueGeneratedNever();
        entity.Property(s => s.InstitutionName).HasMaxLength(200).IsRequired();
        entity.Property(s => s.LogoPath).HasMaxLength(500);
        entity.Property(s => s.VerificationInstructions).HasMaxLength(1000).IsRequired();
        entity.ToTable(t =>
        {
            t.HasCheckConstraint("CK_InstitutionSettings_SingleRow", "\"Id\" = 1");
            t.HasCheckConstraint("CK_InstitutionSettings_ValidityPositive", "\"DefaultCredentialValidityMonths\" > 0");
        });
        entity.HasData(new InstitutionSettings
        {
            Id = 1,
            InstitutionName = "Northbridge Institute",
            VerificationInstructions = "Verification must be performed by authorized institutional staff who must sign in to StudentID.",
            DefaultCredentialValidityMonths = 12,
            UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
    }

    private static void ConfigureStudent(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Student>();
        entity.HasKey(s => s.Id);
        entity.Property(s => s.StudentCode).HasMaxLength(32).IsRequired();
        entity.Property(s => s.FirstName).HasMaxLength(100).IsRequired();
        entity.Property(s => s.LastName).HasMaxLength(100).IsRequired();
        entity.Property(s => s.DocumentNumber).HasMaxLength(50).IsRequired();
        entity.Property(s => s.Email).HasMaxLength(254).IsRequired();
        entity.Property(s => s.Phone).HasMaxLength(30);
        entity.Property(s => s.PhotoPath).HasMaxLength(500);
        entity.Property(s => s.IsActive).HasDefaultValue(true);

        entity.HasIndex(s => s.StudentCode).IsUnique();
        entity.HasIndex(s => s.DocumentNumber).IsUnique();
        entity.HasIndex(s => s.Email);
        entity.HasIndex(s => s.ProgramId);
        entity.HasIndex(s => s.IsActive);

        entity.HasOne(s => s.Program)
            .WithMany(p => p.Students)
            .HasForeignKey(s => s.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureCredential(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Credential>();
        entity.HasKey(c => c.Id);
        entity.Property(c => c.CredentialNumber).HasMaxLength(32).IsRequired();
        entity.Property(c => c.VerificationToken).HasMaxLength(128).IsRequired();
        entity.Property(c => c.Status)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        entity.HasIndex(c => c.CredentialNumber).IsUnique();
        entity.HasIndex(c => c.VerificationToken).IsUnique();
        entity.HasIndex(c => new { c.StudentId, c.CreatedAt });
        entity.HasIndex(c => c.StudentId)
            .IsUnique()
            .HasDatabaseName("IX_Credentials_StudentId_Current")
            .HasFilter("\"Status\" IN ('Active', 'Suspended')");

        entity.ToTable(t =>
        {
            t.HasCheckConstraint(
                "CK_Credentials_Status",
                "\"Status\" IN ('Active', 'Suspended', 'Revoked', 'Superseded')");
            t.HasCheckConstraint(
                "CK_Credentials_DateRange",
                "\"ExpiresAt\" > \"IssuedAt\"");
            t.HasCheckConstraint(
                "CK_Credentials_NotSelfReplaced",
                "\"ReplacedByCredentialId\" IS NULL OR \"ReplacedByCredentialId\" <> \"Id\"");
        });

        entity.HasOne(c => c.Student)
            .WithMany(s => s.Credentials)
            .HasForeignKey(c => c.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(c => c.ReplacedByCredential)
            .WithMany()
            .HasForeignKey(c => c.ReplacedByCredentialId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureAuditLog(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<AuditLog>();
        entity.HasKey(a => a.Id);
        entity.Property(a => a.ActorUserId).HasMaxLength(450);
        entity.Property(a => a.Action).HasMaxLength(100).IsRequired();
        entity.Property(a => a.EntityType).HasMaxLength(100).IsRequired();

        entity.HasIndex(a => a.Timestamp);
        entity.HasIndex(a => new { a.EntityType, a.EntityId });
        entity.HasIndex(a => a.ActorUserId);
        entity.HasIndex(a => a.Action);

        entity.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(a => a.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ApplyUtcDateTimeConverters(ModelBuilder modelBuilder)
    {
        var utcConverter = new ValueConverter<DateTime, DateTime>(
            v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        var nullableUtcConverter = new ValueConverter<DateTime?, DateTime?>(
            v => v.HasValue ? (v.Value.Kind == DateTimeKind.Utc ? v.Value : v.Value.ToUniversalTime()) : v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime))
                {
                    property.SetValueConverter(utcConverter);
                }
                else if (property.ClrType == typeof(DateTime?))
                {
                    property.SetValueConverter(nullableUtcConverter);
                }
            }
        }
    }
}
