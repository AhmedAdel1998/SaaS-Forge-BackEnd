using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Persistence.Contexts;

namespace SaaSForge.Persistence.Tenancy;

public class TenantDatabaseManager : ITenantDatabaseManager
{
    public async Task ProvisionTenantDatabaseAsync(string connectionString, CancellationToken ct = default)
    {
        await using var context = CreateContext(connectionString);
        await context.Database.MigrateAsync(ct);
    }

    public async Task<AdminSeedResult> SeedAdminUserAsync(
        string connectionString,
        string email,
        string passwordHash,
        string firstName,
        string lastName,
        Guid tenantId,
        string? refreshToken = null,
        DateTime? refreshTokenExpiresAt = null,
        string? createdByIp = null,
        CancellationToken ct = default)
    {
        await using var context = CreateContext(connectionString);

        var user = User.Create(email, passwordHash, firstName, lastName, tenantId);

        // Assign TenantAdmin role (seeded by migration)
        var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "TenantAdmin", ct);
        var userRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "User", ct);

        var roles = new List<string>();
        if (adminRole is not null)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = adminRole.Id });
            roles.Add(adminRole.Name);
        }
        if (userRole is not null)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = userRole.Id });
            roles.Add(userRole.Name);
        }

        // Persist the refresh token issued to the caller. Without this row the token returned
        // by tenant registration is unknown to the tenant database and every refresh fails.
        if (!string.IsNullOrEmpty(refreshToken))
        {
            user.RefreshTokens.Add(new RefreshToken
            {
                Token = refreshToken,
                UserId = user.Id,
                ExpiresAt = refreshTokenExpiresAt ?? DateTime.UtcNow.AddDays(7),
                CreatedByIp = createdByIp ?? "unknown",
                FamilyId = Guid.NewGuid()
            });
        }

        context.Users.Add(user);
        await context.SaveChangesAsync(ct);

        // Load permissions for the assigned roles
        var roleIds = user.UserRoles.Select(ur => ur.RoleId).ToList();
        var permissions = await context.RolePermissions
            .Where(rp => roleIds.Contains(rp.RoleId))
            .Select(rp => rp.Permission.Key)
            .Distinct()
            .ToListAsync(ct);

        return new AdminSeedResult
        {
            UserId = user.Id,
            Roles = roles,
            Permissions = permissions
        };
    }

    private static TenantDbContext CreateContext(string connectionString)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TenantDbContext>();
        optionsBuilder.UseSqlServer(connectionString);
        optionsBuilder.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
        var stubTenantService = new ProvisioningTenantService(connectionString);
        return new TenantDbContext(optionsBuilder.Options, stubTenantService);
    }

    private sealed class ProvisioningTenantService(string connectionString) : Shared.Interfaces.ICurrentTenantService
    {
        public Guid? TenantId { get; set; }
        public string? Subdomain { get; set; }
        public string? ConnectionString { get; set; } = connectionString;
        public int RateLimitPerMinute { get; set; } = 60;
        public void SetTenant(Guid tenantId, string subdomain, string connStr, int rateLimitPerMinute = 60) { }
    }
}
