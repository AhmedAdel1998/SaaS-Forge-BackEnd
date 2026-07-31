using SaaSForge.Domain.Common;
using SaaSForge.Domain.Enums;
using SaaSForge.Domain.Events;

namespace SaaSForge.Domain.Entities.Master;

public class Tenant : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Subdomain { get; set; } = string.Empty;
    public string ConnectionString { get; set; } = string.Empty;
    public string AdminEmail { get; set; } = string.Empty;
    public TenantStatus Status { get; set; } = TenantStatus.PendingSetup;
    public string? LogoUrl { get; set; }
    public string? CustomDomain { get; set; }
    public string Timezone { get; set; } = "UTC";
    public string Locale { get; set; } = "en-US";

    public Guid? CurrentSubscriptionId { get; set; }
    public Subscription? CurrentSubscription { get; set; }

    public ICollection<Subscription> Subscriptions { get; set; } = [];

    public static Tenant Create(string name, string subdomain, string adminEmail, string connectionString)
    {
        var tenant = new Tenant
        {
            Name = name,
            Subdomain = subdomain.ToLowerInvariant(),
            AdminEmail = adminEmail,
            ConnectionString = connectionString,
            Status = TenantStatus.PendingSetup
        };

        tenant.AddDomainEvent(new TenantCreatedEvent(tenant.Id, tenant.Subdomain));
        return tenant;
    }

    public void Activate()
    {
        Status = TenantStatus.Active;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Suspend()
    {
        Status = TenantStatus.Suspended;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Deactivate()
    {
        Status = TenantStatus.Deactivated;
        UpdatedAt = DateTime.UtcNow;
    }
}
