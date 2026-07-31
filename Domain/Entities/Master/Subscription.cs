using SaaSForge.Domain.Common;
using SaaSForge.Domain.Enums;
using SaaSForge.Domain.Events;

namespace SaaSForge.Domain.Entities.Master;

public class Subscription : BaseEntity
{
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    public Guid PlanId { get; set; }
    public Plan Plan { get; set; } = null!;

    public SubscriptionStatus Status { get; set; }
    public BillingCycle BillingCycle { get; set; }

    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public DateTime? TrialEndDate { get; set; }
    public DateTime? CancelledAt { get; set; }

    /// <summary>
    /// External payment provider subscription ID (Stripe, Paddle, etc.)
    /// </summary>
    public string? ExternalSubscriptionId { get; set; }
    public string? ExternalCustomerId { get; set; }

    public decimal CurrentPrice { get; set; }
    public string Currency { get; set; } = "USD";

    public static Subscription CreateTrial(Guid tenantId, Guid planId, int trialDays)
    {
        var subscription = new Subscription
        {
            TenantId = tenantId,
            PlanId = planId,
            Status = SubscriptionStatus.Trial,
            BillingCycle = BillingCycle.Monthly,
            StartDate = DateTime.UtcNow,
            TrialEndDate = DateTime.UtcNow.AddDays(trialDays),
            CurrentPrice = 0
        };

        subscription.AddDomainEvent(new SubscriptionChangedEvent(tenantId, planId, SubscriptionStatus.Trial));
        return subscription;
    }

    public void Activate(decimal price, BillingCycle cycle)
    {
        Status = SubscriptionStatus.Active;
        CurrentPrice = price;
        BillingCycle = cycle;
        TrialEndDate = null;
        UpdatedAt = DateTime.UtcNow;

        AddDomainEvent(new SubscriptionChangedEvent(TenantId, PlanId, SubscriptionStatus.Active));
    }

    public void Cancel()
    {
        Status = SubscriptionStatus.Cancelled;
        CancelledAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;

        AddDomainEvent(new SubscriptionChangedEvent(TenantId, PlanId, SubscriptionStatus.Cancelled));
    }
}
