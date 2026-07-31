#nullable enable
namespace SaaSForge.Application.Common.Interfaces;

public interface IRealtimeSender
{
    Task SendToGroupAsync(string groupName, string method, object message, CancellationToken ct = default);
}
