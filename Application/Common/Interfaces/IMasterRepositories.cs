using SaaSForge.Domain.Entities.Master;

namespace SaaSForge.Application.Common.Interfaces;

public interface IMasterTenantRepository : IRepository<Tenant>
{
    Task<Tenant?> GetBySubdomainAsync(string subdomain, CancellationToken ct = default);
    Task<bool> SubdomainExistsAsync(string subdomain, CancellationToken ct = default);
}

public interface IMasterPlanRepository : IRepository<Plan>
{
    Task<List<Plan>> GetActivePlansAsync(CancellationToken ct = default);
}

public interface IMasterSubscriptionRepository : IRepository<Subscription>
{
    Task<Subscription?> GetActiveByTenantAsync(Guid tenantId, CancellationToken ct = default);
    Task<List<Subscription>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default);
}
