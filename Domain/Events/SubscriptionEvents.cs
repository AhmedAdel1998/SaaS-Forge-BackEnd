using SaaSForge.Domain.Common;
using SaaSForge.Domain.Enums;

namespace SaaSForge.Domain.Events;

public sealed class SubscriptionChangedEvent(Guid tenantId, Guid planId, SubscriptionStatus newStatus) : DomainEvent
{
    public Guid TenantId { get; } = tenantId;
    public Guid PlanId { get; } = planId;
    public SubscriptionStatus NewStatus { get; } = newStatus;
}
