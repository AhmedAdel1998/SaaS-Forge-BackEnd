#nullable enable
using Microsoft.AspNetCore.SignalR;
using SaaSForge.Api.Hubs;
using SaaSForge.Application.Common.Interfaces;

namespace SaaSForge.Api.Services;

public class SignalRRealtimeSender(IHubContext<NotificationHub> hubContext) : IRealtimeSender
{
    public async Task SendToGroupAsync(string groupName, string method, object message, CancellationToken ct = default)
    {
        await hubContext.Clients.Group(groupName).SendAsync(method, message, ct);
    }
}
