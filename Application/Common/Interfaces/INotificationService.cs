#nullable enable
namespace SaaSForge.Application.Common.Interfaces;

public interface INotificationService
{
    Task SendToUserAsync(Guid userId, string title, string message, string type, string? actionUrl = null, CancellationToken ct = default);
    Task SendToTenantAsync(Guid tenantId, string title, string message, string type, CancellationToken ct = default);
    Task SendSystemAlertAsync(Guid tenantId, string level, string message, CancellationToken ct = default);
}
