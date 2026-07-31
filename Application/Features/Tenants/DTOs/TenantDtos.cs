using SaaSForge.Application.Features.Auth.DTOs;

namespace SaaSForge.Application.Features.Tenants.DTOs;

public class TenantDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Subdomain { get; set; } = string.Empty;
    public string AdminEmail { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string? CustomDomain { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class TenantRegistrationDto
{
    public TenantDto Tenant { get; set; } = null!;
    public AuthTokensDto Auth { get; set; } = null!;
}

public class TenantDetailDto : TenantDto
{
    public string Timezone { get; set; } = string.Empty;
    public string Locale { get; set; } = string.Empty;
    public SubscriptionSummaryDto? CurrentSubscription { get; set; }
}

public class SubscriptionSummaryDto
{
    public Guid Id { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string BillingCycle { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public DateTime? EndDate { get; set; }
}
