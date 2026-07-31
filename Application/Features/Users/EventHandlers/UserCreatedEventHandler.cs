#nullable enable
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Events;

namespace SaaSForge.Application.Features.Users.EventHandlers;

public class UserCreatedEventHandler(
    INotificationService notificationService,
    ILogger<UserCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<UserCreatedEvent>>
{
    public async Task Handle(DomainEventNotification<UserCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var evt = notification.DomainEvent;
        logger.LogInformation("User created: {UserId} ({Email}) in tenant {TenantId}", evt.UserId, evt.Email, evt.TenantId);

        await notificationService.SendToTenantAsync(
            evt.TenantId,
            "New User Joined",
            $"User {evt.Email} has joined your organization.",
            "info",
            cancellationToken);
    }
}
