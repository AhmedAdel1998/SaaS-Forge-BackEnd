using System.Text.Json;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.FeatureFlags;

public class FeatureFlagService : IFeatureFlagService
{
    private readonly ICacheService _cacheService;
    private readonly ITenantConnectionResolver _tenantResolver;
    private readonly ICurrentTenantService _tenantService;

    public FeatureFlagService(
        ICacheService cacheService,
        ITenantConnectionResolver tenantResolver,
        ICurrentTenantService tenantService)
    {
        _cacheService = cacheService;
        _tenantResolver = tenantResolver;
        _tenantService = tenantService;
    }

    public async Task<bool> IsEnabledAsync(string featureKey, Guid? tenantId = null, CancellationToken ct = default)
    {
        var flags = await GetAllFlagsAsync(tenantId, ct);
        return flags.TryGetValue(featureKey, out var enabled) && enabled;
    }

    public async Task<Dictionary<string, bool>> GetAllFlagsAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        var subdomain = _tenantService.Subdomain;
        if (string.IsNullOrEmpty(subdomain))
            return new Dictionary<string, bool>();

        var effectiveTenantId = tenantId ?? _tenantService.TenantId;
        if (!effectiveTenantId.HasValue)
            return new Dictionary<string, bool>();

        var cacheKey = AppConstants.CacheKeys.FeatureFlags(effectiveTenantId.Value);

        return await _cacheService.GetOrSetAsync(cacheKey, async () =>
        {
            var tenantInfo = await _tenantResolver.ResolveTenantAsync(subdomain, ct);
            if (tenantInfo is null)
                return new Dictionary<string, bool>();

            return JsonSerializer.Deserialize<Dictionary<string, bool>>(tenantInfo.FeatureFlagsJson)
                ?? new Dictionary<string, bool>();
        }, AppConstants.CacheTtl.FeatureFlags, ct) ?? new Dictionary<string, bool>();
    }
}
