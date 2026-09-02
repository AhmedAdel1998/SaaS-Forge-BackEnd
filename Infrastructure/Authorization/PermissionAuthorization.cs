#nullable enable
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using SaaSForge.Shared.Constants;

namespace SaaSForge.Infrastructure.Authorization;

/// <summary>
/// Requires the caller's token to carry a specific permission claim.
/// </summary>
/// <remarks>
/// Permissions are seeded per tenant, assigned to roles and written into the access token, but
/// nothing consumed them: every endpoint was guarded by a bare [Authorize], so any authenticated
/// user could manage users, roles and billing. This requirement is what makes those claims bind.
/// </remarks>
public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return Task.CompletedTask;

        // A tenant administrator implicitly holds every permission inside their tenant, so a
        // newly seeded permission does not lock the tenant's own admin out of their console.
        if (context.User.IsInRole(AppConstants.Roles.TenantAdmin)
            || context.User.IsInRole(AppConstants.Roles.SuperAdmin))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var hasPermission = context.User
            .FindAll(AppConstants.ClaimTypes.Permissions)
            .Any(c => string.Equals(c.Value, requirement.Permission, StringComparison.OrdinalIgnoreCase));

        if (hasPermission)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}

/// <summary>
/// Builds "permission:&lt;key&gt;" policies on demand so permissions can be added without
/// registering a policy for each one at startup.
/// </summary>
public sealed class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    public const string PolicyPrefix = "permission:";

    private readonly DefaultAuthorizationPolicyProvider _fallback;

    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        _fallback = new DefaultAuthorizationPolicyProvider(options);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(PolicyPrefix, StringComparison.OrdinalIgnoreCase))
            return _fallback.GetPolicyAsync(policyName);

        var permission = policyName[PolicyPrefix.Length..];
        var policy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(permission))
            .Build();

        return Task.FromResult<AuthorizationPolicy?>(policy);
    }
}

/// <summary>
/// Guards an endpoint with a permission key, e.g. [HasPermission(Permissions.Users.Create)].
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    public HasPermissionAttribute([StringSyntax("Permission")] string permission)
    {
        Policy = PermissionPolicyProvider.PolicyPrefix + permission;
    }
}
