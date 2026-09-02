using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Persistence.Contexts;

namespace SaaSForge.Persistence.Repositories.Tenant;

public class TenantUserRepository(TenantDbContext context)
    : Repository<User, TenantDbContext>(context), ITenantUserRepository
{
    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
        => await DbSet.FirstOrDefaultAsync(u => u.Email == email, ct);

    public async Task<bool> EmailExistsAsync(string email, CancellationToken ct = default)
        => await DbSet.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct);

    public async Task<User?> GetWithRolesAndPermissionsAsync(Guid userId, CancellationToken ct = default)
        => await DbSet
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role).ThenInclude(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);
}

public class TenantRoleRepository(TenantDbContext context)
    : Repository<Role, TenantDbContext>(context), ITenantRoleRepository
{
    public async Task<Role?> GetByNameAsync(string name, CancellationToken ct = default)
        => await DbSet.FirstOrDefaultAsync(r => r.Name == name, ct);

    public async Task<bool> NameExistsAsync(string name, Guid? excludeRoleId = null, CancellationToken ct = default)
        => await DbSet.IgnoreQueryFilters()
            .AnyAsync(r => r.Name == name && (excludeRoleId == null || r.Id != excludeRoleId), ct);

    public async Task<Role?> GetWithPermissionsAsync(Guid roleId, CancellationToken ct = default)
        => await DbSet
            .Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(r => r.Id == roleId, ct);

    public async Task<Role?> GetWithPermissionsByNameAsync(string name, CancellationToken ct = default)
        => await DbSet
            .Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(r => r.Name == name, ct);

    public async Task AddPermissionAsync(RolePermission rolePermission, CancellationToken ct = default)
        => await Context.RolePermissions.AddAsync(rolePermission, ct);
}

public class TenantPermissionRepository(TenantDbContext context)
    : Repository<Permission, TenantDbContext>(context), ITenantPermissionRepository
{
    public async Task<List<Permission>> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
        => await Context.UserRoles
            .Where(ur => ur.UserId == userId)
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission)
            .Distinct()
            .ToListAsync(ct);

    public async Task<Permission?> GetByKeyAsync(string key, CancellationToken ct = default)
        => await DbSet.FirstOrDefaultAsync(p => p.Key == key, ct);
}

public class TenantAuditLogRepository(TenantDbContext context)
    : Repository<AuditLog, TenantDbContext>(context), ITenantAuditLogRepository
{
    public async Task<List<AuditLog>> GetByEntityAsync(string entityType, string entityId, CancellationToken ct = default)
        => await DbSet
            .Where(a => a.EntityType == entityType && a.EntityId == entityId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(ct);
}
