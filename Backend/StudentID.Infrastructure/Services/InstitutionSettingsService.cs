using Microsoft.EntityFrameworkCore;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class InstitutionSettingsService(StudentDbContext db) : IInstitutionSettingsService
{
    public async Task<InstitutionSettingsDto?> GetAsync(CancellationToken cancellationToken = default)
    {
        return await db.InstitutionSettings
            .AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => new InstitutionSettingsDto(
                s.InstitutionName,
                s.LogoPath,
                s.VerificationInstructions,
                s.DefaultCredentialValidityMonths,
                s.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
