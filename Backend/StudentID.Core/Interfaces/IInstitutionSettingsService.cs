using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IInstitutionSettingsService
{
    Task<InstitutionSettingsDto?> GetAsync(CancellationToken cancellationToken = default);
}
