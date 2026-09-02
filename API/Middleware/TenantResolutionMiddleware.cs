using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Api.Middleware;

public partial class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantResolutionMiddleware> _logger;

    /// <summary>
    /// Non-versioned paths that never need a tenant.
    /// </summary>
    private static readonly string[] ExcludedPrefixes =
    [
        "/health",
        "/hangfire",
        "/swagger",
        "/hubs"
    ];

    /// <summary>
    /// API routes that never need a tenant, written without the version segment. The version is
    /// stripped before matching so both /api/v1/... and /api/v1.0/... resolve identically —
    /// matching the literal versioned strings silently broke tenant sign-up on the documented
    /// /api/v1 form.
    /// </summary>
    private static readonly string[] ExcludedApiPaths =
    [
        "/tenants/resolve",
        "/tenants/register",
        "/subscriptions/plans",
        "/subscriptions/webhook"
    ];

    [GeneratedRegex(@"^/api/v\d+(\.\d+)?(?=/|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ApiVersionPrefixRegex();

    public TenantResolutionMiddleware(RequestDelegate next, ILogger<TenantResolutionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        if (ExcludedPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }

        var isApiPath = path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase);
        var versionlessPath = ApiVersionPrefixRegex().Replace(path, string.Empty);

        if (isApiPath && ExcludedApiPaths.Any(p =>
                versionlessPath.Equals(p, StringComparison.OrdinalIgnoreCase) ||
                versionlessPath.StartsWith(p + "/", StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }

        var endpoint = context.GetEndpoint();
        var allowsAnonymous = endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        var requiresAuthorization = endpoint?.Metadata.GetOrderedMetadata<IAuthorizeData>().Any() == true;
        if (requiresAuthorization && !allowsAnonymous && context.User.Identity?.IsAuthenticated != true)
        {
            // Let the authorization middleware produce the 401 rather than a tenant error.
            await _next(context);
            return;
        }

        var tenantService = context.RequestServices.GetRequiredService<ICurrentTenantService>();
        var tenantResolver = context.RequestServices.GetRequiredService<ITenantConnectionResolver>();

        // Strategy 1: JWT claim (authoritative — a caller cannot point their token at another tenant)
        var subdomain = ResolveFromJwt(context);

        // Strategy 2: explicit header (used by anonymous endpoints such as login)
        if (string.IsNullOrEmpty(subdomain))
            subdomain = context.Request.Headers[AppConstants.Headers.TenantSubdomain].FirstOrDefault();

        // Strategy 3: host subdomain
        if (string.IsNullOrEmpty(subdomain))
            subdomain = ResolveFromHost(context);

        if (string.IsNullOrEmpty(subdomain))
        {
            if (isApiPath)
            {
                _logger.LogWarning("No tenant subdomain provided for {Path}", path);
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new
                {
                    success = false,
                    error = "Tenant subdomain is required. Provide it via the X-Tenant-Subdomain header."
                });
                return;
            }

            await _next(context);
            return;
        }

        var tenantInfo = await tenantResolver.ResolveTenantAsync(subdomain, context.RequestAborted);
        if (tenantInfo is null)
        {
            _logger.LogWarning("Tenant not found for subdomain: {Subdomain}", subdomain);
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new { success = false, error = "Invalid or inactive tenant." });
            return;
        }

        tenantService.SetTenant(tenantInfo.TenantId, tenantInfo.Subdomain, tenantInfo.ConnectionString, tenantInfo.RateLimitPerMinute);

        context.Items["TenantId"] = tenantInfo.TenantId;
        context.Items["RateLimitPerMinute"] = tenantInfo.RateLimitPerMinute;

        _logger.LogDebug("Resolved tenant: {Subdomain} ({TenantId})", subdomain, tenantInfo.TenantId);

        await _next(context);
    }

    private static string? ResolveFromJwt(HttpContext context)
        => context.User.Identity?.IsAuthenticated == true
            ? context.User.FindFirst(AppConstants.ClaimTypes.Subdomain)?.Value
            : null;

    /// <summary>
    /// Reads a tenant subdomain from the host, e.g. acme.saasforge.com -> acme. Infrastructure
    /// hostnames are not tenants, so they are excluded.
    /// </summary>
    private static readonly HashSet<string> NonTenantHostLabels =
        new(StringComparer.OrdinalIgnoreCase) { "www", "api", "app", "admin" };

    private static string? ResolveFromHost(HttpContext context)
    {
        var host = context.Request.Host.Host;
        var parts = host.Split('.');

        if (parts.Length < 3)
            return null;

        var label = parts[0];
        return NonTenantHostLabels.Contains(label) ? null : label;
    }
}
