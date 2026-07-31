using Microsoft.EntityFrameworkCore;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Persistence.Tenancy;

public class TenantConnectionResolver : ITenantConnectionResolver
{
    private readonly MasterDbContext _masterDb;
    private readonly ICacheService _cacheService;

    public TenantConnectionResolver(MasterDbContext masterDb, ICacheService cacheService)
    {
        _masterDb = masterDb;
        _cacheService = cacheService;
    }

    public async Task<string?> ResolveConnectionStringAsync(string subdomain, CancellationToken ct = default)
    {
        var info = await ResolveTenantAsync(subdomain, ct);
        return info?.ConnectionString;
    }

    public async Task<TenantInfo?> ResolveTenantAsync(string subdomain, CancellationToken ct = default)
    {
        var cacheKey = AppConstants.CacheKeys.TenantInfo(subdomain);

        return await _cacheService.GetOrSetAsync(cacheKey, async () =>
        {
            var tenant = await _masterDb.Tenants
                .AsNoTracking()
                .Include(t => t.CurrentSubscription)
                    .ThenInclude(s => s!.Plan)
                .FirstOrDefaultAsync(t => t.Subdomain == subdomain && t.Status == Domain.Enums.TenantStatus.Active, ct);

            if (tenant is null)
                return null!;

            return new TenantInfo
            {
                TenantId = tenant.Id,
                Subdomain = tenant.Subdomain,
                ConnectionString = tenant.ConnectionString,
                PlanName = tenant.CurrentSubscription?.Plan.Name,
                RateLimitPerMinute = tenant.CurrentSubscription?.Plan.RateLimitPerMinute ?? 30,
                FeatureFlagsJson = tenant.CurrentSubscription?.Plan.FeatureFlagsJson ?? "{}"
            };
        }, AppConstants.CacheTtl.TenantConnection, ct);
    }
}
