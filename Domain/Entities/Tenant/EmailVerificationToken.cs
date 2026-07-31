#nullable enable
using SaaSForge.Domain.Common;

namespace SaaSForge.Domain.Entities.Tenant;

public class EmailVerificationToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public bool IsUsed { get; private set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
    public bool IsValid => !IsUsed && !IsExpired;

    private EmailVerificationToken() { }

    public static EmailVerificationToken Create(Guid userId, string tokenHash, TimeSpan? expiry = null)
    {
        return new EmailVerificationToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.Add(expiry ?? TimeSpan.FromHours(24)),
            IsUsed = false
        };
    }

    public void MarkUsed()
    {
        IsUsed = true;
    }
}
