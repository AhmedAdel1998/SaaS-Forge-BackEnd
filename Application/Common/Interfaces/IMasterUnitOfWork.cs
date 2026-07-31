namespace SaaSForge.Application.Common.Interfaces;

public interface IMasterUnitOfWork : IDisposable
{
    IMasterTenantRepository Tenants { get; }
    IMasterPlanRepository Plans { get; }
    IMasterSubscriptionRepository Subscriptions { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
