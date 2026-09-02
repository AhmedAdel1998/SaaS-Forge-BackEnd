using Microsoft.EntityFrameworkCore;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

public class AuditInterceptorTests : IDisposable
{
    private readonly FakeCurrentUserService _currentUser = new()
    {
        UserId = Guid.Parse("33333333-3333-3333-3333-333333333333"),
        Email = "admin@acme.test"
    };

    private readonly TenantDatabaseFixture _fixture;

    public AuditInterceptorTests()
    {
        _fixture = new TenantDatabaseFixture(_currentUser);
    }

    [Fact]
    public async Task Creating_a_user_never_writes_the_password_hash_into_the_audit_log()
    {
        await using var ctx = _fixture.CreateContext();

        ctx.Users.Add(User.Create("secret@acme.test", "SALT.SUPERSECRETHASH", "Secret", "User", Guid.NewGuid()));
        await ctx.SaveChangesAsync();

        var log = await ctx.AuditLogs.SingleAsync(a => a.EntityType == nameof(User));

        Assert.DoesNotContain("SUPERSECRETHASH", log.NewValues);
        Assert.Contains("REDACTED", log.NewValues);
        Assert.Contains("secret@acme.test", log.NewValues);
    }

    [Fact]
    public async Task Refresh_tokens_are_never_copied_into_the_audit_log()
    {
        await using var ctx = _fixture.CreateContext();

        var user = User.Create("session@acme.test", "hash", "Session", "User", Guid.NewGuid());
        user.RefreshTokens.Add(new RefreshToken
        {
            Token = "LIVE-REFRESH-TOKEN-VALUE",
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedByIp = "127.0.0.1"
        });

        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();

        var logs = await ctx.AuditLogs.ToListAsync();

        // Anyone with audit.view could otherwise read a live refresh token and impersonate a user.
        Assert.DoesNotContain(logs, l => l.EntityType == nameof(RefreshToken));
        Assert.All(logs, l => Assert.DoesNotContain("LIVE-REFRESH-TOKEN-VALUE", l.NewValues ?? string.Empty));
    }

    [Fact]
    public async Task Audit_logs_do_not_audit_themselves()
    {
        await using var ctx = _fixture.CreateContext();

        ctx.AuditLogs.Add(new AuditLog
        {
            EntityType = "Manual",
            EntityId = Guid.NewGuid().ToString(),
            Action = Domain.Enums.AuditAction.Update
        });
        await ctx.SaveChangesAsync();

        // One explicit write must produce exactly one row, not a row plus a meta-row about it.
        Assert.Equal(1, await ctx.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task Updates_record_only_the_changed_properties_and_stamp_the_acting_user()
    {
        Guid userId;

        await using (var seed = _fixture.CreateContext())
        {
            var user = User.Create("edit@acme.test", "hash", "Before", "User", Guid.NewGuid());
            seed.Users.Add(user);
            await seed.SaveChangesAsync();
            userId = user.Id;
        }

        await using var ctx = _fixture.CreateContext();
        var loaded = await ctx.Users.SingleAsync(u => u.Id == userId);
        loaded.FirstName = "After";
        await ctx.SaveChangesAsync();

        var log = await ctx.AuditLogs
            .Where(a => a.EntityType == nameof(User) && a.Action == Domain.Enums.AuditAction.Update)
            .SingleAsync();

        Assert.Equal(_currentUser.Email, log.UserEmail);
        Assert.Equal(_currentUser.UserId, log.UserId);
        Assert.Contains("Before", log.OldValues);
        Assert.Contains("After", log.NewValues);
        Assert.DoesNotContain("edit@acme.test", log.NewValues);
    }

    public void Dispose() => _fixture.Dispose();
}
