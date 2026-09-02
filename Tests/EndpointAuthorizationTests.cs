using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using SaaSForge.Api.Controllers;
using SaaSForge.Infrastructure.Authorization;
using Xunit;

namespace SaaSForge.Tests;

/// <summary>
/// Guards the RBAC wiring itself. Permissions are seeded per tenant and embedded in every access
/// token, but nothing consumed them: each endpoint carried a bare [Authorize], so any signed-in
/// user could manage users, roles and billing. These tests fail if an endpoint loses its guard.
/// </summary>
public class EndpointAuthorizationTests
{
    private static IEnumerable<MethodInfo> ActionsOf<TController>() where TController : BaseApiController
        => typeof(TController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

    private static string? PolicyOf(MethodInfo action)
        => action.GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Policy).FirstOrDefault(p => p is not null);

    private static bool IsAnonymous(MethodInfo action)
        => action.GetCustomAttribute<AllowAnonymousAttribute>() is not null;

    public static TheoryData<string, string> GuardedEndpoints() => new()
    {
        { nameof(UsersController.GetUsers), Permissions.Users.View },
        { nameof(UsersController.GetUser), Permissions.Users.View },
        { nameof(UsersController.Create), Permissions.Users.Create },
        { nameof(UsersController.Update), Permissions.Users.Edit },
        { nameof(UsersController.Delete), Permissions.Users.Delete },
        { nameof(UsersController.BulkDelete), Permissions.Users.Delete },
        { nameof(UsersController.LockUser), Permissions.Users.Edit },
        { nameof(UsersController.AssignRoles), Permissions.Roles.Manage },
        { nameof(UsersController.AssignRole), Permissions.Roles.Manage },
        { nameof(UsersController.RemoveRole), Permissions.Roles.Manage },
    };

    [Theory]
    [MemberData(nameof(GuardedEndpoints))]
    public void User_management_endpoints_require_their_permission(string actionName, string expectedPermission)
    {
        var action = typeof(UsersController).GetMethod(actionName)!;
        Assert.Equal(PermissionPolicyProvider.PolicyPrefix + expectedPermission, PolicyOf(action));
    }

    [Fact]
    public void Role_endpoints_require_role_permissions()
    {
        Assert.Equal("permission:roles.view", PolicyOf(typeof(RolesController).GetMethod(nameof(RolesController.GetRoles))!));
        Assert.Equal("permission:roles.view", PolicyOf(typeof(RolesController).GetMethod(nameof(RolesController.GetRole))!));
        Assert.Equal("permission:roles.manage", PolicyOf(typeof(RolesController).GetMethod(nameof(RolesController.Create))!));
        Assert.Equal("permission:roles.manage", PolicyOf(typeof(RolesController).GetMethod(nameof(RolesController.Update))!));
        Assert.Equal("permission:roles.manage", PolicyOf(typeof(RolesController).GetMethod(nameof(RolesController.Delete))!));
    }

    [Fact]
    public void Audit_and_billing_endpoints_require_their_permissions()
    {
        Assert.Equal("permission:audit.view",
            PolicyOf(typeof(AuditController).GetMethod(nameof(AuditController.GetAuditLogs))!));
        Assert.Equal("permission:subscription.view",
            PolicyOf(typeof(SubscriptionsController).GetMethod(nameof(SubscriptionsController.GetTenantSubscriptions))!));
        Assert.Equal("permission:subscription.manage",
            PolicyOf(typeof(SubscriptionsController).GetMethod(nameof(SubscriptionsController.ChangePlan))!));
        Assert.Equal("permission:subscription.manage",
            PolicyOf(typeof(SubscriptionsController).GetMethod(nameof(SubscriptionsController.CancelSubscription))!));
    }

    [Fact]
    public void Every_action_on_a_privileged_controller_is_either_anonymous_or_permission_guarded()
    {
        var controllers = new[]
        {
            typeof(UsersController), typeof(RolesController), typeof(AuditController),
            typeof(PermissionsController), typeof(SubscriptionsController), typeof(TenantsController)
        };

        var unguarded = new List<string>();

        foreach (var controller in controllers)
        {
            foreach (var action in controller
                         .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                         .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any()))
            {
                if (IsAnonymous(action))
                    continue;

                var policy = PolicyOf(action);
                if (policy is null || !policy.StartsWith(PermissionPolicyProvider.PolicyPrefix, StringComparison.Ordinal))
                    unguarded.Add($"{controller.Name}.{action.Name}");
            }
        }

        Assert.True(unguarded.Count == 0,
            "These endpoints are reachable by any authenticated user: " + string.Join(", ", unguarded));
    }

    [Fact]
    public void Credential_endpoints_stay_anonymous_and_rate_limited()
    {
        var auth = typeof(AuthController);

        foreach (var name in new[] { nameof(AuthController.Login), nameof(AuthController.Register),
                                     nameof(AuthController.RefreshToken), nameof(AuthController.ForgotPassword),
                                     nameof(AuthController.ResetPassword) })
        {
            var action = auth.GetMethod(name)!;
            Assert.True(IsAnonymous(action), $"{name} must stay anonymous");

            var limiter = action.GetCustomAttribute<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>();
            Assert.NotNull(limiter);
            Assert.Equal("auth", limiter!.PolicyName);
        }
    }

    [Fact]
    public void Permission_constants_match_the_keys_seeded_into_every_tenant_database()
    {
        using var fixture = new Support.TenantDatabaseFixture();
        using var ctx = fixture.CreateContext();

        var seeded = ctx.Permissions.Select(p => p.Key).OrderBy(k => k).ToList();
        var declared = Permissions.All.OrderBy(k => k).ToList();

        Assert.Equal(declared, seeded);
    }
}
