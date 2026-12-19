using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(LoginRequest request, string remoteIp, CancellationToken cancellationToken = default);
    Task LogoutAsync();
    Task<CurrentUserResponse?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken = default);
}
