using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Enums;
using SaaSForge.Persistence.Contexts;
using MasterTenant = SaaSForge.Domain.Entities.Master.Tenant;
using MasterPlan = SaaSForge.Domain.Entities.Master.Plan;
using MasterSubscription = SaaSForge.Domain.Entities.Master.Subscription;

namespace SaaSForge.Persistence.Repositories.Master;

public class MasterTenantRepository(MasterDbContext context)
    : Repository<MasterTenant, MasterDbContext>(context), IMasterTenantRepository
{
    public async Task<MasterTenant?> GetBySubdomainAsync(string subdomain, CancellationToken ct = default)
        => await DbSet.FirstOrDefaultAsync(t => t.Subdomain == subdomain, ct);

    // Ignores the soft-delete filter: a deleted tenant still occupies the unique Subdomain index,
    // so treating its subdomain as free would fail the insert with a 500 instead of a 409.
    public async Task<bool> SubdomainExistsAsync(string subdomain, CancellationToken ct = default)
        => await DbSet.IgnoreQueryFilters().AnyAsync(t => t.Subdomain == subdomain, ct);
}

public class MasterPlanRepository(MasterDbContext context)
    : Repository<MasterPlan, MasterDbContext>(context), IMasterPlanRepository
{
    public async Task<List<MasterPlan>> GetActivePlansAsync(CancellationToken ct = default)
        => await DbSet.Where(p => p.IsActive).OrderBy(p => p.SortOrder).ToListAsync(ct);
}

public class MasterSubscriptionRepository(MasterDbContext context)
    : Repository<MasterSubscription, MasterDbContext>(context), IMasterSubscriptionRepository
{
    public async Task<MasterSubscription?> GetActiveByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await DbSet
            .Include(s => s.Plan)
            .FirstOrDefaultAsync(s => s.TenantId == tenantId &&
                (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trial), ct);

    public async Task<List<MasterSubscription>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await DbSet
            .Include(s => s.Plan)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
}
