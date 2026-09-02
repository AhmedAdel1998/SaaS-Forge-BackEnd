#nullable enable
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.Services;

public class CacheInvalidationService : ICacheInvalidationService
{
    private readonly ICacheService _cacheService;
    private readonly ILogger<CacheInvalidationService> _logger;

    public CacheInvalidationService(ICacheService cacheService, ILogger<CacheInvalidationService> logger)
    {
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task InvalidateUserPermissionsAsync(Guid userId, CancellationToken ct = default)
    {
        await _cacheService.RemoveAsync(AppConstants.CacheKeys.UserPermissions(userId), ct);
        _logger.LogDebug("Invalidated permission cache for user {UserId}", userId);
    }

    public async Task InvalidateRolePermissionsAsync(Guid roleId, CancellationToken ct = default)
    {
        // A role change can affect any user holding it, so the whole permission namespace goes.
        await _cacheService.RemoveByPrefixAsync(AppConstants.CacheKeys.PermissionPrefix, ct);
        _logger.LogDebug("Invalidated all permission caches due to role {RoleId} change", roleId);
    }

    public async Task InvalidateTenantCacheAsync(string subdomain, CancellationToken ct = default)
    {
        await _cacheService.RemoveAsync(AppConstants.CacheKeys.TenantConnection(subdomain), ct);
        await _cacheService.RemoveAsync(AppConstants.CacheKeys.TenantInfo(subdomain), ct);
        _logger.LogDebug("Invalidated tenant cache for {Subdomain}", subdomain);
    }

    public async Task InvalidateFeatureFlagsAsync(Guid tenantId, CancellationToken ct = default)
    {
        await _cacheService.RemoveAsync(AppConstants.CacheKeys.FeatureFlags(tenantId), ct);
        _logger.LogDebug("Invalidated feature flag cache for tenant {TenantId}", tenantId);
    }

    public async Task InvalidatePlanCacheAsync(Guid planId, CancellationToken ct = default)
    {
        await _cacheService.RemoveAsync(AppConstants.CacheKeys.PlanAll, ct);
        _logger.LogDebug("Invalidated plan cache for {PlanId}", planId);
    }
}
