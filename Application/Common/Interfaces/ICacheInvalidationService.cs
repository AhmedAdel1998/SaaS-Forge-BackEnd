#nullable enable
namespace SaaSForge.Application.Common.Interfaces;

public interface ICacheInvalidationService
{
    Task InvalidateUserPermissionsAsync(Guid userId, CancellationToken ct = default);
    Task InvalidateRolePermissionsAsync(Guid roleId, CancellationToken ct = default);
    Task InvalidateTenantCacheAsync(string subdomain, CancellationToken ct = default);
    Task InvalidatePlanCacheAsync(Guid planId, CancellationToken ct = default);
}
