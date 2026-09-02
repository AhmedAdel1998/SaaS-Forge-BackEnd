using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Roles.Commands;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

public class RoleManagementTests : IDisposable
{
    private readonly TenantDatabaseFixture _fixture = new();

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

    private async Task<List<Guid>> PermissionIdsAsync(params string[] keys)
    {
        await using var ctx = _fixture.CreateContext();
        return await ctx.Permissions.Where(p => keys.Contains(p.Key)).Select(p => p.Id).ToListAsync();
    }

    [Fact]
    public async Task Creating_a_role_stores_its_permissions()
    {
        var permissionIds = await PermissionIdsAsync("users.view", "users.edit");

        Guid roleId;
        await using (var ctx = _fixture.CreateContext())
        {
            var result = await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
                .Handle(new CreateRoleCommand("Support", "Support desk", permissionIds), default);

            Assert.True(result.IsSuccess);
            Assert.Equal(201, result.StatusCode);
            Assert.Equal(2, result.Data!.Permissions.Count);
            roleId = result.Data.Id;
        }

        await using var verify = _fixture.CreateContext();
        var stored = await verify.RolePermissions.CountAsync(rp => rp.RoleId == roleId);
        Assert.Equal(2, stored);
    }

    [Fact]
    public async Task Creating_a_role_with_an_unknown_permission_is_rejected()
    {
        await using var ctx = _fixture.CreateContext();
        var result = await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
            .Handle(new CreateRoleCommand("Broken", null, [Guid.NewGuid()]), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_role_name_is_a_conflict()
    {
        await using (var ctx = _fixture.CreateContext())
        {
            await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
                .Handle(new CreateRoleCommand("Auditor", null, []), default);
        }

        await using var second = _fixture.CreateContext();
        var result = await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(second))
            .Handle(new CreateRoleCommand("Auditor", null, []), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
    }

    [Fact]
    public async Task The_name_of_a_deleted_role_is_reported_as_taken_instead_of_failing_on_insert()
    {
        Guid roleId;
        await using (var ctx = _fixture.CreateContext())
        {
            var created = await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
                .Handle(new CreateRoleCommand("Temporary", null, []), default);
            roleId = created.Data!.Id;
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var deleted = await new DeleteRoleCommandHandler(_fixture.CreateUnitOfWork(ctx), new NoOpAuditLog())
                .Handle(new DeleteRoleCommand(roleId), default);
            Assert.True(deleted.IsSuccess);
        }

        await using var recreate = _fixture.CreateContext();
        var result = await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(recreate))
            .Handle(new CreateRoleCommand("Temporary", null, []), default);

        // The unique index still holds the soft-deleted name, so this must be a clean 409 rather
        // than a unique-constraint violation bubbling up as a 500.
        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
    }

    [Fact]
    public async Task Updating_a_role_replaces_its_permission_set()
    {
        var initial = await PermissionIdsAsync("users.view");
        var replacement = await PermissionIdsAsync("users.view", "roles.view", "audit.view");

        Guid roleId;
        await using (var ctx = _fixture.CreateContext())
        {
            var created = await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
                .Handle(new CreateRoleCommand("Analyst", null, initial), default);
            roleId = created.Data!.Id;
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var handler = new UpdateRoleCommandHandler(
                _fixture.CreateUnitOfWork(ctx), new NoOpCacheInvalidation(), new NoOpAuditLog());

            var result = await handler.Handle(
                new UpdateRoleCommand(roleId, "Analyst", "Read only", replacement), default);

            Assert.True(result.IsSuccess);
            Assert.Equal(3, result.Data!.Permissions.Count);
        }

        await using var verify = _fixture.CreateContext();
        var keys = await verify.RolePermissions
            .Where(rp => rp.RoleId == roleId)
            .Select(rp => rp.Permission.Key)
            .OrderBy(k => k)
            .ToListAsync();

        Assert.Equal(["audit.view", "roles.view", "users.view"], keys);
    }

    [Fact]
    public async Task Renaming_a_role_onto_an_existing_name_is_a_conflict()
    {
        Guid roleId;
        await using (var ctx = _fixture.CreateContext())
        {
            await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
                .Handle(new CreateRoleCommand("Alpha", null, []), default);
            var beta = await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
                .Handle(new CreateRoleCommand("Beta", null, []), default);
            roleId = beta.Data!.Id;
        }

        await using var ctx2 = _fixture.CreateContext();
        var handler = new UpdateRoleCommandHandler(
            _fixture.CreateUnitOfWork(ctx2), new NoOpCacheInvalidation(), new NoOpAuditLog());

        var result = await handler.Handle(new UpdateRoleCommand(roleId, "Alpha", null, []), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
    }

    [Fact]
    public async Task A_role_may_keep_its_own_name_when_updated()
    {
        Guid roleId;
        await using (var ctx = _fixture.CreateContext())
        {
            var created = await new CreateRoleCommandHandler(_fixture.CreateUnitOfWork(ctx))
                .Handle(new CreateRoleCommand("Stable", null, []), default);
            roleId = created.Data!.Id;
        }

        await using var ctx2 = _fixture.CreateContext();
        var handler = new UpdateRoleCommandHandler(
            _fixture.CreateUnitOfWork(ctx2), new NoOpCacheInvalidation(), new NoOpAuditLog());

        var result = await handler.Handle(
            new UpdateRoleCommand(roleId, "Stable", "Updated description", []), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("Updated description", result.Data!.Description);
    }

    [Theory]
    [InlineData("TenantAdmin")]
    [InlineData("User")]
    public async Task System_roles_cannot_be_updated_or_deleted(string roleName)
    {
        Guid roleId;
        await using (var lookup = _fixture.CreateContext())
            roleId = (await lookup.Roles.FirstAsync(r => r.Name == roleName)).Id;

        await using var ctx = _fixture.CreateContext();
        var uow = _fixture.CreateUnitOfWork(ctx);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            new UpdateRoleCommandHandler(uow, new NoOpCacheInvalidation(), new NoOpAuditLog())
                .Handle(new UpdateRoleCommand(roleId, "Renamed", null, []), default));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            new DeleteRoleCommandHandler(uow, new NoOpAuditLog())
                .Handle(new DeleteRoleCommand(roleId), default));
    }

    public void Dispose() => _fixture.Dispose();
}
