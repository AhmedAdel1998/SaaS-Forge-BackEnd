using SaaSForge.Domain.Common;

namespace SaaSForge.Domain.Events;

public sealed class TenantCreatedEvent(Guid tenantId, string subdomain) : DomainEvent
{
    public Guid TenantId { get; } = tenantId;
    public string Subdomain { get; } = subdomain;
}

public sealed class UserCreatedEvent(Guid userId, Guid tenantId, string email) : DomainEvent
{
    public Guid UserId { get; } = userId;
    public Guid TenantId { get; } = tenantId;
    public string Email { get; } = email;
}

public sealed class UserLoggedInEvent(Guid userId, string ipAddress) : DomainEvent
{
    public Guid UserId { get; } = userId;
    public string IpAddress { get; } = ipAddress;
}

public sealed class RoleAssignedEvent(Guid userId, Guid roleId) : DomainEvent
{
    public Guid UserId { get; } = userId;
    public Guid RoleId { get; } = roleId;
}
