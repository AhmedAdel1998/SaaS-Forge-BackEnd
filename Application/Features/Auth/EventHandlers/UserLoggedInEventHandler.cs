#nullable enable
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Events;

namespace SaaSForge.Application.Features.Auth.EventHandlers;

public class UserLoggedInEventHandler(
    IAuditLogService auditLogService,
    ILogger<UserLoggedInEventHandler> logger)
    : INotificationHandler<DomainEventNotification<UserLoggedInEvent>>
{
    public async Task Handle(DomainEventNotification<UserLoggedInEvent> notification, CancellationToken cancellationToken)
    {
        var evt = notification.DomainEvent;
        logger.LogInformation("User {UserId} logged in from {IpAddress}", evt.UserId, evt.IpAddress);

        await auditLogService.LogAsync(
            evt.UserId, null, Domain.Enums.AuditAction.Login, "User",
            evt.UserId.ToString(), ipAddress: evt.IpAddress, ct: cancellationToken);
    }
}
