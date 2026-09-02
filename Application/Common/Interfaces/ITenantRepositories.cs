#nullable enable
using SaaSForge.Domain.Entities.Tenant;

namespace SaaSForge.Application.Common.Interfaces;

public interface ITenantUserRepository : IRepository<User>
{
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);

    /// <summary>
    /// Includes soft-deleted users: the unique index on Email covers deleted rows too, so a
    /// "free" email that is only free because the owner was soft-deleted still fails to insert.
    /// </summary>
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);

    Task<User?> GetWithRolesAndPermissionsAsync(Guid userId, CancellationToken ct = default);
}

public interface ITenantRoleRepository : IRepository<Role>
{
    Task<Role?> GetByNameAsync(string name, CancellationToken ct = default);

    /// <summary>
    /// Includes soft-deleted roles, which still occupy the unique index on Name.
    /// <paramref name="excludeRoleId"/> lets a role keep its own name on update.
    /// </summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeRoleId = null, CancellationToken ct = default);

    Task<Role?> GetWithPermissionsAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>Loads a role by name with its permissions eagerly attached.</summary>
    Task<Role?> GetWithPermissionsByNameAsync(string name, CancellationToken ct = default);
    Task AddPermissionAsync(RolePermission rolePermission, CancellationToken ct = default);
}

public interface ITenantPermissionRepository : IRepository<Permission>
{
    Task<List<Permission>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<Permission?> GetByKeyAsync(string key, CancellationToken ct = default);
}

public interface ITenantAuditLogRepository : IRepository<AuditLog>
{
    Task<List<AuditLog>> GetByEntityAsync(string entityType, string entityId, CancellationToken ct = default);
}

public interface ITenantNotificationRepository : IRepository<AppNotification>
{
    Task<(List<AppNotification> Items, int TotalCount)> GetByUserIdAsync(Guid userId, int pageNumber, int pageSize,
        bool? isRead = null, string? type = null, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default);
    Task<int> MarkAllAsReadAsync(Guid userId, CancellationToken ct = default);
    Task<int> DeleteAllReadAsync(Guid userId, int olderThanDays = 30, CancellationToken ct = default);
}

public interface ITenantRefreshTokenRepository : IRepository<RefreshToken>
{
    Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
    Task RevokeAllByUserAsync(Guid userId, string reason, string? ipAddress = null, CancellationToken ct = default);
    Task RevokeByFamilyAsync(Guid familyId, string reason, string? ipAddress = null, CancellationToken ct = default);
    Task<int> GetActiveCountByUserAsync(Guid userId, CancellationToken ct = default);
}

public interface ITenantPasswordResetTokenRepository : IRepository<PasswordResetToken>
{
    Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
    Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default);
}

public interface ITenantEmailVerificationTokenRepository : IRepository<EmailVerificationToken>
{
    Task<EmailVerificationToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
    Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default);
}

public interface ITenantUsageReportRepository : IRepository<UsageReport>
{
    Task<UsageReport?> GetByTenantMonthAsync(Guid tenantId, int year, int month, CancellationToken ct = default);
}
