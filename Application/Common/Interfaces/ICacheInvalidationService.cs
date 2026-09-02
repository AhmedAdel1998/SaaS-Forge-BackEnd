#nullable enable
namespace SaaSForge.Application.Common.Interfaces;

public interface ICacheInvalidationService
{
    Task InvalidateUserPermissionsAsync(Guid userId, CancellationToken ct = default);
    Task InvalidateRolePermissionsAsync(Guid roleId, CancellationToken ct = default);
    Task InvalidateTenantCacheAsync(string subdomain, CancellationToken ct = default);

    /// <summary>
    /// Drops the cached feature-flag set for a tenant. Required whenever the tenant's plan
    /// changes, otherwise the old plan's flags stay live for the cache TTL.
    /// </summary>
    Task InvalidateFeatureFlagsAsync(Guid tenantId, CancellationToken ct = default);

    Task InvalidatePlanCacheAsync(Guid planId, CancellationToken ct = default);
}
