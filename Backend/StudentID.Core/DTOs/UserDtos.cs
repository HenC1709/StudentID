using System.ComponentModel.DataAnnotations;

namespace StudentID.Core.DTOs;

public sealed record UserListItemDto(
    string Id,
    string Email,
    string FullName,
    string Role,
    bool IsActive,
    DateTime CreatedAt);

public sealed record CreateUserRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(150)] string FullName,
    [Required, MinLength(8), MaxLength(256)] string Password,
    [Required, MaxLength(32)] string Role);

public sealed record UpdateUserRoleRequest(
    [Required, MaxLength(32)] string Role);

public sealed record UpdateUserStatusRequest(
    bool IsActive);
