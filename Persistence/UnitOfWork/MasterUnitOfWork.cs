using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Persistence.Repositories.Master;

namespace SaaSForge.Persistence.UnitOfWork;

public class MasterUnitOfWork : IMasterUnitOfWork
{
    private readonly MasterDbContext _context;
    private IMasterTenantRepository? _tenants;
    private IMasterPlanRepository? _plans;
    private IMasterSubscriptionRepository? _subscriptions;

    public MasterUnitOfWork(MasterDbContext context)
    {
        _context = context;
    }

    public IMasterTenantRepository Tenants => _tenants ??= new MasterTenantRepository(_context);
    public IMasterPlanRepository Plans => _plans ??= new MasterPlanRepository(_context);
    public IMasterSubscriptionRepository Subscriptions => _subscriptions ??= new MasterSubscriptionRepository(_context);

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
        => await _context.SaveChangesAsync(ct);

    /// <summary>
    /// Intentionally does not dispose the DbContext: it is registered with AddDbContext and
    /// therefore owned by the DI scope, which disposes it. Disposing it here would tear down a
    /// context that other scoped services in the same request still hold.
    /// </summary>
    public void Dispose() => GC.SuppressFinalize(this);
}
