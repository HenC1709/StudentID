using Microsoft.AspNetCore.Identity;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Infrastructure.Identity;

public sealed class AuthService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    LoginRateLimiter rateLimiter) : IAuthService
{
    public async Task<LoginResult> LoginAsync(
        LoginRequest request,
        string remoteIp,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var normalizedIp = string.IsNullOrWhiteSpace(remoteIp) ? "unknown" : remoteIp.Trim();

        var (allowed, retryAfterSeconds) = await rateLimiter.TryAcquireAsync(
            normalizedIp,
            normalizedEmail,
            cancellationToken);

        if (!allowed)
        {
            return new LoginResult(LoginOutcome.RateLimited, RetryAfterSeconds: retryAfterSeconds);
        }

        var user = await userManager.FindByEmailAsync(normalizedEmail);
        if (user is null || !user.IsActive)
        {
            return new LoginResult(LoginOutcome.InvalidCredentials);
        }

        var signInResult = await signInManager.PasswordSignInAsync(
            user,
            request.Password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (!signInResult.Succeeded)
        {
            return new LoginResult(LoginOutcome.InvalidCredentials);
        }

        var role = await ResolvePrimaryRoleAsync(user);
        if (role is null)
        {
            await signInManager.SignOutAsync();
            return new LoginResult(LoginOutcome.InvalidCredentials);
        }

        return new LoginResult(
            LoginOutcome.Succeeded,
            new CurrentUserResponse(user.Id, user.Email ?? normalizedEmail, user.FullName, role));
    }

    public Task LogoutAsync() => signInManager.SignOutAsync();

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
        {
            await signInManager.SignOutAsync();
            return null;
        }

        var role = await ResolvePrimaryRoleAsync(user);
        if (role is null)
        {
            await signInManager.SignOutAsync();
            return null;
        }

        return new CurrentUserResponse(user.Id, user.Email ?? string.Empty, user.FullName, role);
    }

    private async Task<string?> ResolvePrimaryRoleAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return Roles.All.FirstOrDefault(r => roles.Contains(r, StringComparer.OrdinalIgnoreCase));
    }
}
