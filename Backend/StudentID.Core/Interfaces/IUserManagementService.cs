using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IUserManagementService
{
    Task<IReadOnlyList<UserListItemDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<UserListItemDto>> CreateAsync(CreateUserRequest request, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserListItemDto>> UpdateRoleAsync(string targetUserId, UpdateUserRoleRequest request, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserListItemDto>> UpdateStatusAsync(string targetUserId, UpdateUserStatusRequest request, string actorUserId, CancellationToken cancellationToken = default);
}
