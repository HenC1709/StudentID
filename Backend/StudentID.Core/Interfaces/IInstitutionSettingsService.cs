using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IInstitutionSettingsService
{
    Task<InstitutionSettingsDto?> GetAsync(CancellationToken cancellationToken = default);
    Task<InstitutionBrandingDto?> GetBrandingAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<InstitutionSettingsDto>> UpdateAsync(
        UpdateInstitutionSettingsRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<InstitutionSettingsDto>> UploadLogoAsync(
        Stream content,
        long contentLength,
        string actorUserId,
        CancellationToken cancellationToken = default);
    Task<PhotoFileResult?> GetLogoAsync(CancellationToken cancellationToken = default);
}
