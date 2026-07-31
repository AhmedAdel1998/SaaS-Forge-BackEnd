#nullable enable
using SaaSForge.Domain.Common;

namespace SaaSForge.Domain.Entities.Tenant;

public class AppNotification : BaseEntity
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "info", "success", "warning", "error"
    };

    public Guid UserId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public string Type { get; private set; } = "info";
    public bool IsRead { get; private set; }
    public string? ActionUrl { get; private set; }
    public DateTime? ReadAt { get; private set; }

    private AppNotification() { }

    public static AppNotification Create(Guid userId, string title, string message, string type, string? actionUrl = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Message is required.", nameof(message));

        if (!AllowedTypes.Contains(type))
            throw new ArgumentException($"Type must be one of: {string.Join(", ", AllowedTypes)}", nameof(type));

        return new AppNotification
        {
            UserId = userId,
            Title = title.Length > 200 ? title[..200] : title,
            Message = message.Length > 1000 ? message[..1000] : message,
            Type = type.ToLowerInvariant(),
            ActionUrl = actionUrl?.Length > 500 ? actionUrl[..500] : actionUrl,
            IsRead = false
        };
    }

    public void MarkAsRead()
    {
        IsRead = true;
        ReadAt = DateTime.UtcNow;
    }
}
