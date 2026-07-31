using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Application.Features.Notifications.Commands;
using SaaSForge.Application.Features.Notifications.Queries;

namespace SaaSForge.Api.Controllers;

[Authorize]
public class NotificationsController : BaseApiController
{
    /// <summary>
    /// Get paginated notifications for the current user
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetNotifications([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20,
        [FromQuery] bool? isRead = null, [FromQuery] string? type = null)
    {
        var result = await Mediator.Send(new GetNotificationsQuery(pageNumber, pageSize, isRead, type));
        return HandleResult(result);
    }

    /// <summary>
    /// Mark a notification as read
    /// </summary>
    [HttpPatch("{notificationId:guid}/read")]
    public async Task<IActionResult> MarkAsRead(Guid notificationId)
    {
        var result = await Mediator.Send(new MarkNotificationReadCommand(notificationId));
        return HandleResult(result);
    }

    /// <summary>
    /// Mark all notifications as read
    /// </summary>
    [HttpPatch("read-all")]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var result = await Mediator.Send(new MarkAllNotificationsReadCommand());
        return HandleResult(result);
    }

    /// <summary>
    /// Delete a notification
    /// </summary>
    [HttpDelete("{notificationId:guid}")]
    public async Task<IActionResult> Delete(Guid notificationId)
    {
        var result = await Mediator.Send(new DeleteNotificationCommand(notificationId));
        return HandleResult(result);
    }

    /// <summary>
    /// Delete all read notifications
    /// </summary>
    [HttpDelete("all-read")]
    public async Task<IActionResult> DeleteAllRead()
    {
        var result = await Mediator.Send(new DeleteAllReadNotificationsCommand());
        return HandleResult(result);
    }
}
