#nullable enable
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.Services;

public class CurrentTenantService : ICurrentTenantService
{
    public Guid? TenantId { get; private set; }
    public string? Subdomain { get; private set; }
    public string? ConnectionString { get; private set; }
    public int RateLimitPerMinute { get; private set; } = 60;

    public void SetTenant(Guid tenantId, string subdomain, string connectionString, int rateLimitPerMinute = 60)
    {
        TenantId = tenantId;
        Subdomain = subdomain;
        ConnectionString = connectionString;
        RateLimitPerMinute = rateLimitPerMinute;
    }
}
