using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Common;

namespace SaaSForge.Persistence.Repositories;

public class Repository<T, TContext>(TContext context) : IRepository<T>
    where T : BaseEntity
    where TContext : DbContext
{
    protected readonly TContext Context = context;
    protected readonly DbSet<T> DbSet = context.Set<T>();

    /// <summary>
    /// Looks the entity up through the DbSet so global query filters (soft delete)
    /// are honoured. DbSet.FindAsync bypasses those filters and would resurrect
    /// soft-deleted rows.
    /// </summary>
    public async Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await DbSet.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<List<T>> GetAllAsync(CancellationToken ct = default)
        => await DbSet.ToListAsync(ct);

    public async Task<T> AddAsync(T entity, CancellationToken ct = default)
    {
        await DbSet.AddAsync(entity, ct);
        return entity;
    }

    public Task UpdateAsync(T entity, CancellationToken ct = default)
    {
        entity.UpdatedAt = DateTime.UtcNow;

        // Only attach when the entity is not already tracked. Calling DbSet.Update on a
        // tracked graph marks *every* property of *every* reachable entity as modified,
        // which rewrites unrelated rows (roles, permissions) and floods the audit log.
        if (Context.Entry(entity).State == EntityState.Detached)
            DbSet.Update(entity);

        return Task.CompletedTask;
    }

    public Task DeleteAsync(T entity, CancellationToken ct = default)
    {
        entity.IsDeleted = true;
        entity.UpdatedAt = DateTime.UtcNow;

        if (Context.Entry(entity).State == EntityState.Detached)
            DbSet.Update(entity);

        return Task.CompletedTask;
    }

    public IQueryable<T> Query() => DbSet.AsQueryable();
}
