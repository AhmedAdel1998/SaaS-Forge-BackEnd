using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace SaaSForge.Api.Middleware;

public class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantResolutionMiddleware> _logger;

    // Paths that don't require tenant resolution
    private static readonly string[] ExcludedPaths =
    [
        "/api/v1.0/tenants/resolve",
        "/api/v1.0/tenants/register",
        "/api/v1.0/subscriptions/plans",
        "/health",
        "/hangfire",
        "/swagger",
        "/hubs"
    ];

    public TenantResolutionMiddleware(RequestDelegate next, ILogger<TenantResolutionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;

        // Skip tenant resolution for excluded paths
        if (ExcludedPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }

        var endpoint = context.GetEndpoint();
        var allowsAnonymous = endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        var requiresAuthorization = endpoint?.Metadata.GetOrderedMetadata<IAuthorizeData>().Any() == true;
        if (requiresAuthorization && !allowsAnonymous && context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        var tenantService = context.RequestServices.GetRequiredService<ICurrentTenantService>();
        var tenantResolver = context.RequestServices.GetRequiredService<ITenantConnectionResolver>();

        // Strategy 1: Resolve from JWT claims
        var subdomain = ResolvefromJwt(context);

        // Strategy 2: Resolve from header
        if (string.IsNullOrEmpty(subdomain))
            subdomain = context.Request.Headers[AppConstants.Headers.TenantSubdomain].FirstOrDefault();

        // Strategy 3: Resolve from subdomain in host
        if (string.IsNullOrEmpty(subdomain))
            subdomain = ResolveFromHost(context);

        if (string.IsNullOrEmpty(subdomain))
        {
            // No tenant context — return error for API endpoints that need one
            if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("No tenant subdomain provided for {Path}", path);
                context.Response.StatusCode = 400;
                await context.Response.WriteAsJsonAsync(new { error = "Tenant subdomain is required. Provide it via the X-Tenant-Subdomain header." });
                return;
            }

            await _next(context);
            return;
        }

        var tenantInfo = await tenantResolver.ResolveTenantAsync(subdomain);
        if (tenantInfo is null)
        {
            _logger.LogWarning("Tenant not found for subdomain: {Subdomain}", subdomain);
            context.Response.StatusCode = 400;
            await context.Response.WriteAsJsonAsync(new { error = "Invalid or inactive tenant." });
            return;
        }

        tenantService.SetTenant(tenantInfo.TenantId, tenantInfo.Subdomain, tenantInfo.ConnectionString, tenantInfo.RateLimitPerMinute);

        // Store tenant info in HttpContext for rate limiting
        context.Items["TenantId"] = tenantInfo.TenantId;
        context.Items["RateLimitPerMinute"] = tenantInfo.RateLimitPerMinute;

        _logger.LogDebug("Resolved tenant: {Subdomain} ({TenantId})", subdomain, tenantInfo.TenantId);

        await _next(context);
    }

    private static string? ResolvefromJwt(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            return context.User.FindFirst(AppConstants.ClaimTypes.Subdomain)?.Value;
        }
        return null;
    }

    private static string? ResolveFromHost(HttpContext context)
    {
        var host = context.Request.Host.Host;
        var parts = host.Split('.');

        // e.g., acme.saasforge.com → acme
        if (parts.Length >= 3)
            return parts[0];

        return null;
    }
}
