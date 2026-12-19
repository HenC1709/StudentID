using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface ICredentialCardService
{
    Task<CredentialCardDto?> GetCardPreviewAsync(Guid credentialId, CancellationToken cancellationToken = default);
    Task<PdfFileResult?> GeneratePdfAsync(Guid credentialId, CancellationToken cancellationToken = default);
}
