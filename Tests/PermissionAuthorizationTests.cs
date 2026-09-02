using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using SaaSForge.Infrastructure.Authorization;
using SaaSForge.Shared.Constants;
using Xunit;

namespace SaaSForge.Tests;

public class PermissionAuthorizationTests
{
    private static ClaimsPrincipal Principal(string[] permissions, string[]? roles = null)
    {
        var claims = permissions.Select(p => new Claim(AppConstants.ClaimTypes.Permissions, p)).ToList();
        claims.AddRange((roles ?? []).Select(r => new Claim(ClaimTypes.Role, r)));
        claims.Add(new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test"));
    }

    private static async Task<bool> Evaluate(ClaimsPrincipal user, string permission)
    {
        var context = new AuthorizationHandlerContext(
            [new PermissionRequirement(permission)], user, resource: null);

        await new PermissionAuthorizationHandler().HandleAsync(context);
        return context.HasSucceeded;
    }

    [Fact]
    public async Task A_user_holding_the_permission_is_allowed()
    {
        Assert.True(await Evaluate(Principal(["users.view", "users.create"]), "users.create"));
    }

    [Fact]
    public async Task A_user_without_the_permission_is_denied()
    {
        // This is the whole point of the change: previously every endpoint was guarded only by
        // [Authorize], so a plain "User" could create and delete other users.
        Assert.False(await Evaluate(Principal(["users.view"], ["User"]), "users.delete"));
        Assert.False(await Evaluate(Principal([], ["User"]), "roles.manage"));
        Assert.False(await Evaluate(Principal([], ["User"]), "audit.view"));
        Assert.False(await Evaluate(Principal([], ["User"]), "subscription.manage"));
    }

    [Fact]
    public async Task A_tenant_admin_is_allowed_without_an_explicit_permission_claim()
    {
        Assert.True(await Evaluate(Principal([], [AppConstants.Roles.TenantAdmin]), "users.delete"));
        Assert.True(await Evaluate(Principal([], [AppConstants.Roles.SuperAdmin]), "audit.view"));
    }

    [Fact]
    public async Task An_unauthenticated_principal_is_denied()
    {
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());
        Assert.False(await Evaluate(anonymous, "users.view"));
    }

    [Fact]
    public async Task Permission_matching_is_case_insensitive_but_not_a_prefix_match()
    {
        Assert.True(await Evaluate(Principal(["Users.View"]), "users.view"));
        Assert.False(await Evaluate(Principal(["users.view"]), "users.view.all"));
        Assert.False(await Evaluate(Principal(["users"]), "users.view"));
    }

    [Fact]
    public async Task The_policy_provider_builds_a_permission_policy_on_demand()
    {
        var provider = new PermissionPolicyProvider(Options.Create(new AuthorizationOptions()));

        var policy = await provider.GetPolicyAsync(PermissionPolicyProvider.PolicyPrefix + "roles.manage");

        Assert.NotNull(policy);
        var requirement = Assert.Single(policy!.Requirements.OfType<PermissionRequirement>());
        Assert.Equal("roles.manage", requirement.Permission);
    }

    [Fact]
    public void The_attribute_maps_a_permission_key_to_its_policy_name()
    {
        var attribute = new HasPermissionAttribute(Permissions.Subscription.Manage);
        Assert.Equal("permission:subscription.manage", attribute.Policy);
    }
}
