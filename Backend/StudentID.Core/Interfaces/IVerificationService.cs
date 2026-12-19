using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IVerificationService
{
    Task<VerificationResult> VerifyByTokenAsync(string rawToken, string actorUserId, CancellationToken cancellationToken = default);
    Task<VerificationResult> VerifyByCredentialNumberAsync(string rawCredentialNumber, string actorUserId, CancellationToken cancellationToken = default);
    Task<PhotoFileResult?> GetCredentialPhotoAsync(string rawCredentialNumber, CancellationToken cancellationToken = default);
}
