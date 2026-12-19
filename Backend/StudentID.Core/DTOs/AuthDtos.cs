using System.ComponentModel.DataAnnotations;

namespace StudentID.Core.DTOs;

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(256)] string Password);

public sealed record CurrentUserResponse(
    string Id,
    string Email,
    string FullName,
    string Role);

public sealed record CsrfTokenResponse(string Token);

public sealed record ApiErrorResponse(string Error);

public enum LoginOutcome
{
    Succeeded,
    InvalidCredentials,
    RateLimited
}

public sealed record LoginResult(
    LoginOutcome Outcome,
    CurrentUserResponse? User = null,
    int? RetryAfterSeconds = null);
