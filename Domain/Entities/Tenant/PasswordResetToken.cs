#nullable enable
using SaaSForge.Domain.Common;

namespace SaaSForge.Domain.Entities.Tenant;

public class PasswordResetToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public bool IsUsed { get; private set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
    public bool IsValid => !IsUsed && !IsExpired;

    private PasswordResetToken() { }

    public static PasswordResetToken Create(Guid userId, string tokenHash, TimeSpan? expiry = null)
    {
        return new PasswordResetToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.Add(expiry ?? TimeSpan.FromHours(1)),
            IsUsed = false
        };
    }

    public void MarkUsed()
    {
        IsUsed = true;
    }
}
