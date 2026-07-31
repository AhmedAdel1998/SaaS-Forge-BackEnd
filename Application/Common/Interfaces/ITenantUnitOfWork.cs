#nullable enable
namespace SaaSForge.Application.Common.Interfaces;

public interface ITenantUnitOfWork : IDisposable
{
    ITenantUserRepository Users { get; }
    ITenantRoleRepository Roles { get; }
    ITenantPermissionRepository Permissions { get; }
    ITenantAuditLogRepository AuditLogs { get; }
    ITenantNotificationRepository Notifications { get; }
    ITenantRefreshTokenRepository RefreshTokens { get; }
    ITenantPasswordResetTokenRepository PasswordResetTokens { get; }
    ITenantEmailVerificationTokenRepository EmailVerificationTokens { get; }
    ITenantUsageReportRepository UsageReports { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
