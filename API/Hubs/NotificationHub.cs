using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SaaSForge.Shared.Constants;

namespace SaaSForge.Api.Hubs;

[Authorize]
public class NotificationHub : Hub
{
    private readonly ILogger<NotificationHub> _logger;

    public NotificationHub(ILogger<NotificationHub> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// The JWT "sub" claim is renamed to ClaimTypes.NameIdentifier by the bearer handler's
    /// default inbound claim mapping, so looking only for "sub" always came back empty and
    /// aborted every connection. Check both spellings.
    /// </summary>
    private static string? GetUserId(ClaimsPrincipal? user)
        => user?.FindFirst(ClaimTypes.NameIdentifier)?.Value
           ?? user?.FindFirst(AppConstants.ClaimTypes.UserId)?.Value;

    public override async Task OnConnectedAsync()
    {
        var tenantId = Context.User?.FindFirst(AppConstants.ClaimTypes.TenantId)?.Value;
        var userId = GetUserId(Context.User);

        if (string.IsNullOrEmpty(tenantId) || string.IsNullOrEmpty(userId))
        {
            _logger.LogWarning("SignalR connection rejected: missing tenant or user claims. ConnectionId={ConnectionId}", Context.ConnectionId);
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"tenant:{tenantId}");
        await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");

        _logger.LogInformation("SignalR connected: User={UserId}, Tenant={TenantId}, ConnectionId={ConnectionId}",
            userId, tenantId, Context.ConnectionId);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var tenantId = Context.User?.FindFirst(AppConstants.ClaimTypes.TenantId)?.Value;
        var userId = GetUserId(Context.User);

        if (!string.IsNullOrEmpty(tenantId))
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"tenant:{tenantId}");

        if (!string.IsNullOrEmpty(userId))
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user:{userId}");

        if (exception is not null)
            _logger.LogWarning(exception, "SignalR disconnected with error: ConnectionId={ConnectionId}", Context.ConnectionId);
        else
            _logger.LogInformation("SignalR disconnected: ConnectionId={ConnectionId}", Context.ConnectionId);

        await base.OnDisconnectedAsync(exception);
    }
}

public interface INotificationClient
{
    Task ReceiveNotification(NotificationMessage message);
    Task SubscriptionUpdated(SubscriptionUpdateMessage message);
    Task SystemAlert(AlertMessage message);
}

public class NotificationMessage
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Type { get; set; } = "info"; // info, success, warning, error
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class SubscriptionUpdateMessage
{
    public string PlanName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime EffectiveDate { get; set; }
}

public class AlertMessage
{
    public string Level { get; set; } = "info";
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
