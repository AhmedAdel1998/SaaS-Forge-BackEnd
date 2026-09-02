#nullable enable
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Persistence.Repositories.Tenant;

namespace SaaSForge.Persistence.UnitOfWork;

public class TenantUnitOfWork : ITenantUnitOfWork
{
    private readonly TenantDbContext _context;
    private ITenantUserRepository? _users;
    private ITenantRoleRepository? _roles;
    private ITenantPermissionRepository? _permissions;
    private ITenantAuditLogRepository? _auditLogs;
    private ITenantNotificationRepository? _notifications;
    private ITenantRefreshTokenRepository? _refreshTokens;
    private ITenantPasswordResetTokenRepository? _passwordResetTokens;
    private ITenantEmailVerificationTokenRepository? _emailVerificationTokens;
    private ITenantUsageReportRepository? _usageReports;

    public TenantUnitOfWork(TenantDbContext context)
    {
        _context = context;
    }

    public ITenantUserRepository Users => _users ??= new TenantUserRepository(_context);
    public ITenantRoleRepository Roles => _roles ??= new TenantRoleRepository(_context);
    public ITenantPermissionRepository Permissions => _permissions ??= new TenantPermissionRepository(_context);
    public ITenantAuditLogRepository AuditLogs => _auditLogs ??= new TenantAuditLogRepository(_context);
    public ITenantNotificationRepository Notifications => _notifications ??= new TenantNotificationRepository(_context);
    public ITenantRefreshTokenRepository RefreshTokens => _refreshTokens ??= new TenantRefreshTokenRepository(_context);
    public ITenantPasswordResetTokenRepository PasswordResetTokens => _passwordResetTokens ??= new TenantPasswordResetTokenRepository(_context);
    public ITenantEmailVerificationTokenRepository EmailVerificationTokens => _emailVerificationTokens ??= new TenantEmailVerificationTokenRepository(_context);
    public ITenantUsageReportRepository UsageReports => _usageReports ??= new TenantUsageReportRepository(_context);

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
        => await _context.SaveChangesAsync(ct);

    /// <summary>
    /// Intentionally does not dispose the DbContext: it is registered with AddDbContext and
    /// therefore owned by the DI scope, which disposes it. Disposing it here would tear down a
    /// context that other scoped services in the same request still hold.
    /// </summary>
    public void Dispose() => GC.SuppressFinalize(this);
}
