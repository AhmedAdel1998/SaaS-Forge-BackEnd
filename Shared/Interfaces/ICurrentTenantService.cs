#nullable enable
namespace SaaSForge.Shared.Interfaces;

public interface ICurrentTenantService
{
    Guid? TenantId { get; }
    string? Subdomain { get; }
    string? ConnectionString { get; }
    int RateLimitPerMinute { get; }
    void SetTenant(Guid tenantId, string subdomain, string connectionString, int rateLimitPerMinute = 60);
}
