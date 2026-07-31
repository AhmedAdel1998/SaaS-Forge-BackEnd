#nullable enable
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Persistence.Contexts;

namespace SaaSForge.Persistence.Repositories.Tenant;

public class TenantNotificationRepository(TenantDbContext context)
    : Repository<AppNotification, TenantDbContext>(context), ITenantNotificationRepository
{
    public async Task<(List<AppNotification> Items, int TotalCount)> GetByUserIdAsync(
        Guid userId, int pageNumber, int pageSize, bool? isRead = null, string? type = null, CancellationToken ct = default)
    {
        var query = DbSet.AsNoTracking()
            .Where(n => n.UserId == userId && !n.IsDeleted);

        if (isRead.HasValue)
            query = query.Where(n => n.IsRead == isRead.Value);

        if (!string.IsNullOrWhiteSpace(type))
            query = query.Where(n => n.Type == type);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default)
    {
        return await DbSet.CountAsync(n => n.UserId == userId && !n.IsRead && !n.IsDeleted, ct);
    }

    public async Task<int> MarkAllAsReadAsync(Guid userId, CancellationToken ct = default)
    {
        return await DbSet
            .Where(n => n.UserId == userId && !n.IsRead && !n.IsDeleted)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAt, DateTime.UtcNow), ct);
    }

    public async Task<int> DeleteAllReadAsync(Guid userId, int olderThanDays = 30, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-olderThanDays);
        return await DbSet
            .Where(n => n.UserId == userId && n.IsRead && !n.IsDeleted && n.CreatedAt < cutoff)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsDeleted, true)
                .SetProperty(n => n.UpdatedAt, DateTime.UtcNow), ct);
    }
}

public class TenantRefreshTokenRepository(TenantDbContext context)
    : Repository<RefreshToken, TenantDbContext>(context), ITenantRefreshTokenRepository
{
    public async Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
    {
        return await DbSet.FirstOrDefaultAsync(rt => rt.Token == tokenHash, ct);
    }

    public async Task RevokeAllByUserAsync(Guid userId, string reason, string? ipAddress = null, CancellationToken ct = default)
    {
        await DbSet
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(rt => rt.RevokedAt, DateTime.UtcNow)
                .SetProperty(rt => rt.RevokedByIp, ipAddress)
                .SetProperty(rt => rt.RevokedReason, reason), ct);
    }

    public async Task RevokeByFamilyAsync(Guid familyId, string reason, string? ipAddress = null, CancellationToken ct = default)
    {
        await DbSet
            .Where(rt => rt.FamilyId == familyId && rt.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(rt => rt.RevokedAt, DateTime.UtcNow)
                .SetProperty(rt => rt.RevokedByIp, ipAddress)
                .SetProperty(rt => rt.RevokedReason, reason), ct);
    }

    public async Task<int> GetActiveCountByUserAsync(Guid userId, CancellationToken ct = default)
    {
        return await DbSet.CountAsync(rt => rt.UserId == userId && rt.RevokedAt == null && rt.ExpiresAt > DateTime.UtcNow, ct);
    }
}

public class TenantPasswordResetTokenRepository(TenantDbContext context)
    : Repository<PasswordResetToken, TenantDbContext>(context), ITenantPasswordResetTokenRepository
{
    public async Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
    {
        return await DbSet.FirstOrDefaultAsync(t => t.TokenHash == tokenHash && !t.IsDeleted, ct);
    }

    public async Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        await DbSet
            .Where(t => t.UserId == userId && !t.IsUsed && !t.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsUsed, true), ct);
    }
}

public class TenantEmailVerificationTokenRepository(TenantDbContext context)
    : Repository<EmailVerificationToken, TenantDbContext>(context), ITenantEmailVerificationTokenRepository
{
    public async Task<EmailVerificationToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
    {
        return await DbSet.FirstOrDefaultAsync(t => t.TokenHash == tokenHash && !t.IsDeleted, ct);
    }

    public async Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        await DbSet
            .Where(t => t.UserId == userId && !t.IsUsed && !t.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsUsed, true), ct);
    }
}

public class TenantUsageReportRepository(TenantDbContext context)
    : Repository<UsageReport, TenantDbContext>(context), ITenantUsageReportRepository
{
    public async Task<UsageReport?> GetByTenantMonthAsync(Guid tenantId, int year, int month, CancellationToken ct = default)
    {
        return await DbSet.FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Year == year && r.Month == month, ct);
    }
}
