using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IAuditService
{
    Task<PagedResponse<AuditLogItemDto>> ListAsync(
        AuditQueryParameters query,
        bool isAdmin,
        CancellationToken cancellationToken = default);
}
