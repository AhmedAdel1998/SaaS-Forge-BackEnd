namespace SaaSForge.Application.Common.Interfaces;

public interface ITenantDatabaseManager
{
    Task ProvisionTenantDatabaseAsync(string connectionString, CancellationToken ct = default);

    /// <summary>
    /// Creates the tenant's first admin user. When <paramref name="refreshToken"/> is supplied it
    /// is persisted alongside the user so the token handed back at registration actually works.
    /// </summary>
    Task<AdminSeedResult> SeedAdminUserAsync(
        string connectionString,
        string email,
        string passwordHash,
        string firstName,
        string lastName,
        Guid tenantId,
        string? refreshToken = null,
        DateTime? refreshTokenExpiresAt = null,
        string? createdByIp = null,
        CancellationToken ct = default);
}

public class AdminSeedResult
{
    public Guid UserId { get; set; }
    public List<string> Roles { get; set; } = [];
    public List<string> Permissions { get; set; } = [];
}
