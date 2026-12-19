using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudentID.Core.Constants;
using StudentID.Core.Entities;
using StudentID.Infrastructure.Persistence;

namespace StudentID.Infrastructure.Identity;

public static class IdentitySeeder
{
    public static async Task SeedDevelopmentAsync(
        IServiceProvider services,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();

        var connectionString = db.Database.GetConnectionString();
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            var csb = new SqliteConnectionStringBuilder(connectionString);
            if (!string.IsNullOrWhiteSpace(csb.DataSource)
                && csb.DataSource != ":memory:"
                && !File.Exists(csb.DataSource))
            {
                logger.LogWarning(
                    "SQLite database file '{DatabasePath}' does not exist yet. Run 'dotnet tool run dotnet-ef database update' before starting.",
                    csb.DataSource);
                return;
            }
        }

        var appliedMigrations = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
        var pendingMigrations = await db.Database.GetPendingMigrationsAsync(cancellationToken);
        if (!appliedMigrations.Any() || pendingMigrations.Any())
        {
            logger.LogWarning(
                "Database has unapplied migrations. Run 'dotnet tool run dotnet-ef database update' before seeding Identity roles/admin.");
            return;
        }

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var roleName in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!roleResult.Succeeded)
                {
                    logger.LogError(
                        "Failed to create role {Role}: {Errors}",
                        roleName,
                        string.Join("; ", roleResult.Errors.Select(e => e.Description)));
                    return;
                }
            }
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var existingAdmins = await userManager.GetUsersInRoleAsync(Roles.Admin);
        if (existingAdmins.Count > 0)
        {
            return;
        }

        var adminEmail = configuration["BootstrapAdmin:Email"]?.Trim();
        var adminPassword = configuration["BootstrapAdmin:Password"];
        var adminFullName = configuration["BootstrapAdmin:FullName"]?.Trim();
        if (string.IsNullOrWhiteSpace(adminFullName))
        {
            adminFullName = "System Administrator";
        }

        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning(
                "No Admin user exists and BootstrapAdmin credentials are not configured in dotnet user-secrets.");
            return;
        }

        var existingUser = await userManager.FindByEmailAsync(adminEmail);
        if (existingUser is null)
        {
            existingUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = adminFullName,
                EmailConfirmed = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(existingUser, adminPassword);
            if (!createResult.Succeeded)
            {
                logger.LogError(
                    "Failed to bootstrap development Admin account: {Errors}",
                    string.Join("; ", createResult.Errors.Select(e => e.Description)));
                return;
            }

            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = null,
                Action = "UserCreated",
                EntityType = "User",
                EntityId = Guid.TryParse(existingUser.Id, out var parsedId) ? parsedId : null,
                Timestamp = DateTime.UtcNow,
                NewValues = JsonSerializer.Serialize(new
                {
                    userId = existingUser.Id,
                    email = existingUser.Email,
                    fullName = existingUser.FullName
                })
            });
        }

        var addRoleResult = await userManager.AddToRoleAsync(existingUser, Roles.Admin);
        if (!addRoleResult.Succeeded)
        {
            logger.LogError(
                "Failed to assign Admin role during bootstrap: {Errors}",
                string.Join("; ", addRoleResult.Errors.Select(e => e.Description)));
            return;
        }

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = null,
            Action = "RoleAssigned",
            EntityType = "User",
            EntityId = Guid.TryParse(existingUser.Id, out var roleUserId) ? roleUserId : null,
            Timestamp = DateTime.UtcNow,
            NewValues = JsonSerializer.Serialize(new
            {
                userId = existingUser.Id,
                role = Roles.Admin
            })
        });

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Bootstrapped initial development Admin account for {Email}.", adminEmail);
    }
}
