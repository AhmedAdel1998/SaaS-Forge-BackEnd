using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Users.Commands;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

public class UserRoleManagementTests : IDisposable
{
    private readonly TenantDatabaseFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new()
    {
        UserId = Guid.Parse("44444444-4444-4444-4444-444444444444"),
        Email = "admin@acme.test"
    };

    private sealed class NoOpCacheInvalidation : ICacheInvalidationService
    {
        public Task InvalidateUserPermissionsAsync(Guid userId, CancellationToken ct = default) => Task.CompletedTask;
        public Task InvalidateRolePermissionsAsync(Guid roleId, CancellationToken ct = default) => Task.CompletedTask;
        public Task InvalidateTenantCacheAsync(string subdomain, CancellationToken ct = default) => Task.CompletedTask;
        public Task InvalidateFeatureFlagsAsync(Guid tenantId, CancellationToken ct = default) => Task.CompletedTask;
        public Task InvalidatePlanCacheAsync(Guid planId, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class NoOpAuditLog : IAuditLogService
    {
        public Task LogAsync(Guid? userId, string? userEmail, AuditAction action, string entityType,
            string? entityId = null, string? oldValues = null, string? newValues = null,
            string? ipAddress = null, CancellationToken ct = default) => Task.CompletedTask;
    }

    private async Task<Guid> SeedUserAsync(string email, params string[] roleNames)
    {
        await using var ctx = _fixture.CreateContext();
        var user = User.Create(email, "salt.hash", "Test", "User", _fixture.TenantService.TenantId!.Value);

        foreach (var name in roleNames)
        {
            var role = await ctx.Roles.FirstAsync(r => r.Name == name);
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        }

        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();
        return user.Id;
    }

    [Fact]
    public async Task Assigning_a_role_to_an_existing_user_persists_the_new_link()
    {
        var userId = await SeedUserAsync("assign@acme.test", "User");

        Guid adminRoleId;
        await using (var lookup = _fixture.CreateContext())
            adminRoleId = (await lookup.Roles.FirstAsync(r => r.Name == "TenantAdmin")).Id;

        await using (var ctx = _fixture.CreateContext())
        {
            // Adding a child to a tracked parent used to be tracked as an UPDATE of a row that
            // does not exist, which surfaced to the caller as a 409 concurrency conflict.
            var result = await new AssignRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
                .Handle(new AssignRoleCommand(userId, adminRoleId), default);

            Assert.True(result.IsSuccess);
        }

        await using var verify = _fixture.CreateContext();
        var roles = await verify.UserRoles
            .Where(ur => ur.UserId == userId)
            .Select(ur => ur.Role.Name)
            .ToListAsync();

        Assert.Equal(2, roles.Count);
        Assert.Contains("TenantAdmin", roles);
    }

    [Fact]
    public async Task Assigning_a_role_the_user_already_has_is_a_conflict()
    {
        var userId = await SeedUserAsync("dup-role@acme.test", "User");

        Guid userRoleId;
        await using (var lookup = _fixture.CreateContext())
            userRoleId = (await lookup.Roles.FirstAsync(r => r.Name == "User")).Id;

        await using var ctx = _fixture.CreateContext();
        var result = await new AssignRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
            .Handle(new AssignRoleCommand(userId, userRoleId), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
    }

    [Fact]
    public async Task Replacing_a_users_roles_swaps_the_links_without_leaving_orphans()
    {
        var userId = await SeedUserAsync("replace@acme.test", "User");

        Guid adminRoleId;
        await using (var lookup = _fixture.CreateContext())
            adminRoleId = (await lookup.Roles.FirstAsync(r => r.Name == "TenantAdmin")).Id;

        await using (var ctx = _fixture.CreateContext())
        {
            var handler = new AssignUserRolesCommandHandler(
                _fixture.CreateUnitOfWork(ctx), new NoOpCacheInvalidation(), new NoOpAuditLog(),
                NullLogger<AssignUserRolesCommandHandler>.Instance);

            var result = await handler.Handle(new AssignUserRolesCommand(userId, [adminRoleId]), default);
            Assert.True(result.IsSuccess);
        }

        await using var verify = _fixture.CreateContext();
        var roles = await verify.UserRoles
            .Where(ur => ur.UserId == userId)
            .Select(ur => ur.Role.Name)
            .ToListAsync();

        Assert.Equal(["TenantAdmin"], roles);
    }

    [Fact]
    public async Task Replacing_roles_with_an_unknown_role_id_is_rejected_before_any_change()
    {
        var userId = await SeedUserAsync("badrole@acme.test", "User");

        await using (var ctx = _fixture.CreateContext())
        {
            var handler = new AssignUserRolesCommandHandler(
                _fixture.CreateUnitOfWork(ctx), new NoOpCacheInvalidation(), new NoOpAuditLog(),
                NullLogger<AssignUserRolesCommandHandler>.Instance);

            var result = await handler.Handle(new AssignUserRolesCommand(userId, [Guid.NewGuid()]), default);

            Assert.False(result.IsSuccess);
            Assert.Equal(400, result.StatusCode);
        }

        await using var verify = _fixture.CreateContext();
        Assert.Equal(1, await verify.UserRoles.CountAsync(ur => ur.UserId == userId));
    }

    [Fact]
    public async Task The_last_tenant_admin_cannot_be_deleted()
    {
        var adminId = await SeedUserAsync("only-admin@acme.test", "TenantAdmin");

        await using var ctx = _fixture.CreateContext();
        var handler = new DeleteUserCommandHandler(
            _fixture.CreateUnitOfWork(ctx), _currentUser, new NoOpCacheInvalidation(), new NoOpAuditLog(),
            NullLogger<DeleteUserCommandHandler>.Instance);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new DeleteUserCommand(adminId), default));
    }

    [Fact]
    public async Task A_user_cannot_delete_their_own_account()
    {
        var userId = await SeedUserAsync("self@acme.test", "User");
        _currentUser.UserId = userId;

        await using var ctx = _fixture.CreateContext();
        var handler = new DeleteUserCommandHandler(
            _fixture.CreateUnitOfWork(ctx), _currentUser, new NoOpCacheInvalidation(), new NoOpAuditLog(),
            NullLogger<DeleteUserCommandHandler>.Instance);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new DeleteUserCommand(userId), default));
    }

    [Fact]
    public async Task Deleting_a_user_soft_deletes_them_and_revokes_their_refresh_tokens()
    {
        var keptAdminId = await SeedUserAsync("keeper@acme.test", "TenantAdmin");
        var victimId = await SeedUserAsync("victim@acme.test", "TenantAdmin");

        await using (var ctx = _fixture.CreateContext())
        {
            ctx.RefreshTokens.Add(new RefreshToken
            {
                Token = "victim-token",
                UserId = victimId,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                CreatedByIp = "1.1.1.1"
            });
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var handler = new DeleteUserCommandHandler(
                _fixture.CreateUnitOfWork(ctx), _currentUser, new NoOpCacheInvalidation(), new NoOpAuditLog(),
                NullLogger<DeleteUserCommandHandler>.Instance);

            var result = await handler.Handle(new DeleteUserCommand(victimId), default);
            Assert.True(result.IsSuccess);
        }

        await using var verify = _fixture.CreateContext();

        Assert.Null(await verify.Users.SingleOrDefaultAsync(u => u.Id == victimId));
        Assert.NotNull(await verify.Users.SingleOrDefaultAsync(u => u.Id == keptAdminId));

        var token = await verify.RefreshTokens.SingleAsync(t => t.Token == "victim-token");
        Assert.False(token.IsActive);
        Assert.Equal("User deleted", token.RevokedReason);
    }

    public void Dispose() => _fixture.Dispose();
}
