namespace SaaSForge.Shared.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    Guid? TenantId { get; }
    List<string> Roles { get; }
    List<string> Permissions { get; }
}
