#nullable enable
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Persistence.Contexts;

namespace SaaSForge.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly TenantDbContext _dbContext;
    private readonly IRealtimeSender _realtimeSender;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        TenantDbContext dbContext,
        IRealtimeSender realtimeSender,
        ILogger<NotificationService> logger)
    {
        _dbContext = dbContext;
        _realtimeSender = realtimeSender;
        _logger = logger;
    }

    public async Task SendToUserAsync(Guid userId, string title, string message, string type, string? actionUrl = null, CancellationToken ct = default)
    {
        var notification = AppNotification.Create(userId, title, message, type, actionUrl);
        _dbContext.Notifications.Add(notification);
        await _dbContext.SaveChangesAsync(ct);

        await _realtimeSender.SendToGroupAsync($"user:{userId}", "ReceiveNotification", new
        {
            notification.Id,
            notification.Title,
            notification.Message,
            notification.Type,
            notification.ActionUrl,
            notification.CreatedAt
        }, ct);
    }

    public async Task SendToTenantAsync(Guid tenantId, string title, string message, string type, CancellationToken ct = default)
    {
        await _realtimeSender.SendToGroupAsync($"tenant:{tenantId}", "ReceiveNotification", new
        {
            Title = title,
            Message = message,
            Type = type,
            CreatedAt = DateTime.UtcNow
        }, ct);
    }

    public async Task SendSystemAlertAsync(Guid tenantId, string level, string message, CancellationToken ct = default)
    {
        _logger.LogWarning("System alert for tenant {TenantId}: [{Level}] {Message}", tenantId, level, message);

        await _realtimeSender.SendToGroupAsync($"tenant:{tenantId}", "SystemAlert", new
        {
            Level = level,
            Message = message,
            Timestamp = DateTime.UtcNow
        }, ct);
    }
}
