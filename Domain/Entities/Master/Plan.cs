using SaaSForge.Domain.Common;
using SaaSForge.Domain.Enums;

namespace SaaSForge.Domain.Entities.Master;

public class Plan : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public PlanTier Tier { get; set; }
    public decimal MonthlyPrice { get; set; }
    public decimal YearlyPrice { get; set; }
    public int MaxUsers { get; set; }
    public long MaxStorageBytes { get; set; }
    public int MaxApiCallsPerMonth { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// JSON-serialized feature flags for this plan.
    /// Example: {"analytics": true, "export": true, "sso": false}
    /// </summary>
    public string FeatureFlagsJson { get; set; } = "{}";

    /// <summary>
    /// Requests per minute allowed for this plan
    /// </summary>
    public int RateLimitPerMinute { get; set; } = 60;

    public int TrialDays { get; set; } = 14;
    public int SortOrder { get; set; }

    public ICollection<Subscription> Subscriptions { get; set; } = [];
}
