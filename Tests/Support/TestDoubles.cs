using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Persistence.Interceptors;
using SaaSForge.Persistence.UnitOfWork;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Tests.Support;

public sealed class FakeCurrentTenantService : ICurrentTenantService
{
    public Guid? TenantId { get; private set; } = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    public string? Subdomain { get; private set; } = "acme";

    /// <summary>Left null so TenantDbContext.OnConfiguring does not override the test provider.</summary>
    public string? ConnectionString => null;

    public int RateLimitPerMinute { get; private set; } = 60;

    public void SetTenant(Guid tenantId, string subdomain, string connectionString, int rateLimitPerMinute = 60)
    {
        TenantId = tenantId;
        Subdomain = subdomain;
        RateLimitPerMinute = rateLimitPerMinute;
    }
}

public sealed class FakeCurrentUserService : ICurrentUserService
{
    public Guid? UserId { get; set; }
    public string? Email { get; set; }
    public Guid? TenantId { get; set; }
    public List<string> Roles { get; set; } = [];
    public List<string> Permissions { get; set; } = [];
}

/// <summary>
/// A tenant database backed by SQLite in-memory, kept open for the lifetime of the fixture so the
/// schema survives between contexts.
/// </summary>
public sealed class TenantDatabaseFixture : IDisposable
{
    private readonly SqliteConnection _connection;

    public TenantDatabaseFixture(ICurrentUserService? currentUser = null)
    {
        CurrentUser = currentUser ?? new FakeCurrentUserService();
        TenantService = new FakeCurrentTenantService();

        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var seed = CreateContext();
        seed.Database.EnsureCreated();
    }

    public ICurrentUserService CurrentUser { get; }
    public FakeCurrentTenantService TenantService { get; }

    public TenantDbContext CreateContext(bool withInterceptors = true)
    {
        var builder = new DbContextOptionsBuilder<TenantDbContext>().UseSqlite(_connection);

        if (withInterceptors)
        {
            builder.AddInterceptors(new AuditableEntityInterceptor(CurrentUser));
        }

        return new TenantDbContext(builder.Options, TenantService);
    }

    public ITenantUnitOfWork CreateUnitOfWork(TenantDbContext context) => new TenantUnitOfWork(context);

    public void Dispose()
    {
        _connection.Dispose();
    }
}

public static class TestJwt
{
    public const string Secret = "unit-test-secret-key-that-is-definitely-long-enough-for-hmac-sha256-0123456789";

    public static IOptions<JwtSettings> Settings(int accessMinutes = 15, int refreshDays = 7) =>
        Options.Create(new JwtSettings
        {
            Secret = Secret,
            Issuer = "SaaSForge.Tests",
            Audience = "SaaSForge.Tests.Client",
            AccessTokenExpirationMinutes = accessMinutes,
            RefreshTokenExpirationDays = refreshDays
        });
}
