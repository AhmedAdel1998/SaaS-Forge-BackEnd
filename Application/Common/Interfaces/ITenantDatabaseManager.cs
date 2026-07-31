using SaaSForge.Application.Features.Auth.DTOs;

namespace SaaSForge.Application.Common.Interfaces;

public interface ITenantDatabaseManager
{
    Task ProvisionTenantDatabaseAsync(string connectionString, CancellationToken ct = default);
    Task<AdminSeedResult> SeedAdminUserAsync(string connectionString, string email, string passwordHash, string firstName, string lastName, Guid tenantId, CancellationToken ct = default);
}

public class AdminSeedResult
{
    public Guid UserId { get; set; }
    public List<string> Roles { get; set; } = [];
    public List<string> Permissions { get; set; } = [];
}
