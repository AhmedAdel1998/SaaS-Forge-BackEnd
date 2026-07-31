using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Persistence.DesignTime;

public class TenantDbContextFactory : IDesignTimeDbContextFactory<TenantDbContext>
{
    public TenantDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Path.Combine(Directory.GetCurrentDirectory(), "..", "API"))
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        // Use the master DB connection as a template for tenant migration generation
        var connectionString = configuration.GetConnectionString("MasterDatabase")!
            .Replace("SaaSForge_Master", "SaaSForge_Tenant_Template");

        var optionsBuilder = new DbContextOptionsBuilder<TenantDbContext>();
        optionsBuilder.UseSqlServer(connectionString);

        var tenantService = new DesignTimeCurrentTenantService(connectionString);
        return new TenantDbContext(optionsBuilder.Options, tenantService);
    }
}

/// <summary>
/// Stub tenant service for design-time migration generation only.
/// </summary>
internal sealed class DesignTimeCurrentTenantService : ICurrentTenantService
{
    public DesignTimeCurrentTenantService(string connectionString)
    {
        ConnectionString = connectionString;
    }

    public Guid? TenantId { get; set; }
    public string? Subdomain { get; set; }
    public string? ConnectionString { get; set; }
    public int RateLimitPerMinute { get; set; } = 60;
    public void SetTenant(Guid tenantId, string subdomain, string connectionString, int rateLimitPerMinute = 60)
    {
        TenantId = tenantId;
        Subdomain = subdomain;
        ConnectionString = connectionString;
        RateLimitPerMinute = rateLimitPerMinute;
    }
}
