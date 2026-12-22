using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Entities;
using StudentID.Core.Interfaces;
using StudentID.Infrastructure.Identity;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Services;

public sealed class UserManagementService(
    StudentDbContext db,
    UserManager<ApplicationUser> userManager) : IUserManagementService
{
    public async Task<IReadOnlyList<UserListItemDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var users = await db.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAt)
            .ThenBy(u => u.Email)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.FullName,
                u.IsActive,
                u.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var userRoles = await (
            from ur in db.UserRoles.AsNoTracking()
            join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            select new { ur.UserId, RoleName = r.Name ?? string.Empty })
            .ToListAsync(cancellationToken);

        var roleLookup = userRoles
            .GroupBy(x => x.UserId)
            .ToDictionary(
                g => g.Key,
                g => Roles.All.FirstOrDefault(r =>
                    g.Any(x => string.Equals(x.RoleName, r, StringComparison.OrdinalIgnoreCase))) ?? string.Empty);

        return users
            .Select(u => new UserListItemDto(
                u.Id,
                u.Email ?? string.Empty,
                u.FullName,
                roleLookup.GetValueOrDefault(u.Id, string.Empty),
                u.IsActive,
                u.CreatedAt))
            .ToList();
    }

    public async Task<ServiceResult<UserListItemDto>> CreateAsync(
        CreateUserRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var fullName = request.FullName.Trim();
        var canonicalRole = ResolveCanonicalRole(request.Role);

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(fullName))
        {
            return ServiceResult<UserListItemDto>.Validation("Email and full name are required.");
        }

        if (canonicalRole is null)
        {
            return ServiceResult<UserListItemDto>.Validation(
                $"Invalid role. Allowed roles: {string.Join(", ", Roles.All)}.");
        }

        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            return ServiceResult<UserListItemDto>.Conflict("A user with this email already exists.");
        }

        var now = DateTime.UtcNow;
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = now
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return ServiceResult<UserListItemDto>.Validation(
                string.Join(" ", createResult.Errors.Select(e => e.Description)));
        }

        var roleResult = await userManager.AddToRoleAsync(user, canonicalRole);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            return ServiceResult<UserListItemDto>.Validation(
                string.Join(" ", roleResult.Errors.Select(e => e.Description)));
        }

        var entityId = Guid.TryParse(user.Id, out var parsed) ? parsed : (Guid?)null;
        db.AuditLogs.AddRange(
            new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "UserCreated",
                EntityType = "User",
                EntityId = entityId,
                Timestamp = now,
                NewValues = JsonSerializer.Serialize(new { userId = user.Id, user.Email, user.FullName, user.IsActive })
            },
            new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "RoleAssigned",
                EntityType = "User",
                EntityId = entityId,
                Timestamp = now,
                NewValues = JsonSerializer.Serialize(new { userId = user.Id, user.Email, role = canonicalRole })
            });

        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<UserListItemDto>.Ok(
            new UserListItemDto(user.Id, user.Email ?? email, user.FullName, canonicalRole, user.IsActive, user.CreatedAt));
    }

    public async Task<ServiceResult<UserListItemDto>> UpdateRoleAsync(
        string targetUserId,
        UpdateUserRoleRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var canonicalRole = ResolveCanonicalRole(request.Role);
        if (canonicalRole is null)
        {
            return ServiceResult<UserListItemDto>.Validation(
                $"Invalid role. Allowed roles: {string.Join(", ", Roles.All)}.");
        }

        var user = await userManager.FindByIdAsync(targetUserId);
        if (user is null)
        {
            return ServiceResult<UserListItemDto>.NotFound("User not found.");
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        var currentPrimaryRole = Roles.All.FirstOrDefault(r =>
            currentRoles.Contains(r, StringComparer.OrdinalIgnoreCase)) ?? string.Empty;

        var isRemovingAdmin = string.Equals(currentPrimaryRole, Roles.Admin, StringComparison.OrdinalIgnoreCase)
                              && !string.Equals(canonicalRole, Roles.Admin, StringComparison.OrdinalIgnoreCase);

        if (isRemovingAdmin)
        {
            if (string.Equals(targetUserId, actorUserId, StringComparison.Ordinal))
            {
                return ServiceResult<UserListItemDto>.Conflict("You cannot remove your own Admin role.");
            }

            if (await CountActiveAdminsAsync(cancellationToken) <= 1 && user.IsActive)
            {
                return ServiceResult<UserListItemDto>.Conflict("Cannot remove the Admin role from the last active administrator.");
            }
        }

        if (currentRoles.Count > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removeResult.Succeeded)
            {
                return ServiceResult<UserListItemDto>.Validation(
                    string.Join(" ", removeResult.Errors.Select(e => e.Description)));
            }
        }

        var addResult = await userManager.AddToRoleAsync(user, canonicalRole);
        if (!addResult.Succeeded)
        {
            return ServiceResult<UserListItemDto>.Validation(
                string.Join(" ", addResult.Errors.Select(e => e.Description)));
        }

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "RoleAssigned",
            EntityType = "User",
            EntityId = Guid.TryParse(user.Id, out var parsed) ? parsed : null,
            Timestamp = DateTime.UtcNow,
            PreviousValues = JsonSerializer.Serialize(new { userId = user.Id, role = currentPrimaryRole }),
            NewValues = JsonSerializer.Serialize(new { userId = user.Id, role = canonicalRole })
        });

        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<UserListItemDto>.Ok(
            new UserListItemDto(user.Id, user.Email ?? string.Empty, user.FullName, canonicalRole, user.IsActive, user.CreatedAt));
    }

    public async Task<ServiceResult<UserListItemDto>> UpdateStatusAsync(
        string targetUserId,
        UpdateUserStatusRequest request,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(targetUserId);
        if (user is null)
        {
            return ServiceResult<UserListItemDto>.NotFound("User not found.");
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        var currentPrimaryRole = Roles.All.FirstOrDefault(r =>
            currentRoles.Contains(r, StringComparer.OrdinalIgnoreCase)) ?? string.Empty;

        if (!request.IsActive)
        {
            if (string.Equals(targetUserId, actorUserId, StringComparison.Ordinal))
            {
                return ServiceResult<UserListItemDto>.Conflict("You cannot deactivate your own account.");
            }

            if (string.Equals(currentPrimaryRole, Roles.Admin, StringComparison.OrdinalIgnoreCase)
                && user.IsActive
                && await CountActiveAdminsAsync(cancellationToken) <= 1)
            {
                return ServiceResult<UserListItemDto>.Conflict("Cannot deactivate the last active administrator.");
            }
        }

        var previousActive = user.IsActive;
        user.IsActive = request.IsActive;
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            return ServiceResult<UserListItemDto>.Validation(
                string.Join(" ", updateResult.Errors.Select(e => e.Description)));
        }

        if (!user.IsActive)
        {
            await userManager.UpdateSecurityStampAsync(user);
        }

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = "UserUpdated",
            EntityType = "User",
            EntityId = Guid.TryParse(user.Id, out var parsed) ? parsed : null,
            Timestamp = DateTime.UtcNow,
            PreviousValues = JsonSerializer.Serialize(new { userId = user.Id, isActive = previousActive }),
            NewValues = JsonSerializer.Serialize(new { userId = user.Id, isActive = user.IsActive })
        });

        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<UserListItemDto>.Ok(
            new UserListItemDto(user.Id, user.Email ?? string.Empty, user.FullName, currentPrimaryRole, user.IsActive, user.CreatedAt));
    }

    private async Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken)
    {
        return await (
            from ur in db.UserRoles.AsNoTracking()
            join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            join u in db.Users.AsNoTracking() on ur.UserId equals u.Id
            where r.Name == Roles.Admin && u.IsActive
            select u.Id)
            .Distinct()
            .CountAsync(cancellationToken);
    }

    private static string? ResolveCanonicalRole(string rawRole) =>
        Roles.All.FirstOrDefault(r => string.Equals(r, rawRole?.Trim(), StringComparison.OrdinalIgnoreCase));
}
