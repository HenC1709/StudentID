using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface ICredentialService
{
    Task<PagedResponse<CredentialDto>> ListAsync(CredentialQueryParameters query, CancellationToken cancellationToken = default);
    Task<CredentialDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CredentialDto>?> ListByStudentAsync(Guid studentId, CancellationToken cancellationToken = default);
    Task<ServiceResult<CredentialDto>> IssueAsync(IssueCredentialRequest request, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<CredentialDto>> RenewAsync(Guid id, RenewCredentialRequest? request, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<CredentialDto>> SuspendAsync(Guid id, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<CredentialDto>> ReactivateAsync(Guid id, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<CredentialDto>> RevokeAsync(Guid id, string actorUserId, CancellationToken cancellationToken = default);
    Task<string?> GetVerificationTokenAsync(Guid id, CancellationToken cancellationToken = default);
}
