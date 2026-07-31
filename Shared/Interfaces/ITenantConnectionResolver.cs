namespace SaaSForge.Shared.Interfaces;

public interface ITenantConnectionResolver
{
    Task<string?> ResolveConnectionStringAsync(string subdomain, CancellationToken ct = default);
    Task<TenantInfo?> ResolveTenantAsync(string subdomain, CancellationToken ct = default);
}

public class TenantInfo
{
    public Guid TenantId { get; set; }
    public string Subdomain { get; set; } = string.Empty;
    public string ConnectionString { get; set; } = string.Empty;
    public string? PlanName { get; set; }
    public int RateLimitPerMinute { get; set; }
    public string FeatureFlagsJson { get; set; } = "{}";
}
