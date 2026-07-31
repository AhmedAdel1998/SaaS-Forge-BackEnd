#nullable enable
using SaaSForge.Domain.Common;

namespace SaaSForge.Domain.Entities.Tenant;

public class RefreshToken : BaseEntity
{
    public string Token { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByToken { get; set; }
    public string? RevokedReason { get; set; }
    public string CreatedByIp { get; set; } = string.Empty;
    public string? RevokedByIp { get; set; }

    /// <summary>
    /// Token family for reuse detection. All rotated tokens share a FamilyId.
    /// </summary>
    public Guid FamilyId { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Device fingerprint (User-Agent + hashed IP) for security monitoring.
    /// </summary>
    public string? DeviceFingerprint { get; set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
    public bool IsRevoked => RevokedAt.HasValue;
    public bool IsActive => !IsRevoked && !IsExpired;
}
