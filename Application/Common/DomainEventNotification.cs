#nullable enable
using MediatR;
using SaaSForge.Domain.Common;

namespace SaaSForge.Application.Common;

public class DomainEventNotification<TDomainEvent>(TDomainEvent domainEvent) : INotification
    where TDomainEvent : DomainEvent
{
    public TDomainEvent DomainEvent { get; } = domainEvent;
}
