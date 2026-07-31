#nullable enable
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Events;

namespace SaaSForge.Application.Features.Subscriptions.EventHandlers;

public class SubscriptionChangedEventHandler(
    INotificationService notificationService,
    ICacheInvalidationService cacheInvalidation,
    ILogger<SubscriptionChangedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<SubscriptionChangedEvent>>
{
    public async Task Handle(DomainEventNotification<SubscriptionChangedEvent> notification, CancellationToken cancellationToken)
    {
        var evt = notification.DomainEvent;
        logger.LogInformation("Subscription changed for tenant {TenantId}: Plan={PlanId}, Status={Status}",
            evt.TenantId, evt.PlanId, evt.NewStatus);

        await cacheInvalidation.InvalidatePlanCacheAsync(evt.PlanId, cancellationToken);

        await notificationService.SendSystemAlertAsync(
            evt.TenantId,
            "info",
            $"Your subscription has been updated to status: {evt.NewStatus}",
            cancellationToken);
    }
}
