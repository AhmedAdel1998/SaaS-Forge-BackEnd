using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SaaSForge.Api.Middleware;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

public class TenantResolutionMiddlewareTests
{
    private sealed class FakeTenantConnectionResolver : ITenantConnectionResolver
    {
        public List<string> Requested { get; } = [];
        public HashSet<string> Known { get; } = new(StringComparer.OrdinalIgnoreCase) { "acme" };

        public Task<string?> ResolveConnectionStringAsync(string subdomain, CancellationToken ct = default)
            => Task.FromResult<string?>(Known.Contains(subdomain) ? "Server=test" : null);

        public Task<TenantInfo?> ResolveTenantAsync(string subdomain, CancellationToken ct = default)
        {
            Requested.Add(subdomain);
            if (!Known.Contains(subdomain))
                return Task.FromResult<TenantInfo?>(null);

            return Task.FromResult<TenantInfo?>(new TenantInfo
            {
                TenantId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"),
                Subdomain = subdomain,
                ConnectionString = "Server=test",
                RateLimitPerMinute = 60,
                FeatureFlagsJson = "{}"
            });
        }
    }

    private static (HttpContext Context, FakeTenantConnectionResolver Resolver) BuildContext(
        string path, string? subdomainHeader = null, string? host = null)
    {
        var resolver = new FakeTenantConnectionResolver();

        var services = new ServiceCollection();
        services.AddSingleton<ICurrentTenantService, FakeCurrentTenantService>();
        services.AddSingleton<ITenantConnectionResolver>(resolver);

        var context = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider()
        };
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        if (subdomainHeader is not null)
            context.Request.Headers[AppConstants.Headers.TenantSubdomain] = subdomainHeader;

        if (host is not null)
            context.Request.Host = new HostString(host);

        return (context, resolver);
    }

    private static async Task<bool> Invoke(HttpContext context, FakeTenantConnectionResolver resolver)
    {
        var reachedNext = false;
        var middleware = new TenantResolutionMiddleware(
            _ => { reachedNext = true; return Task.CompletedTask; },
            NullLogger<TenantResolutionMiddleware>.Instance);

        await middleware.InvokeAsync(context);
        return reachedNext;
    }

    [Theory]
    [InlineData("/api/v1/tenants/register")]
    [InlineData("/api/v1.0/tenants/register")]
    [InlineData("/api/v1/tenants/resolve")]
    [InlineData("/api/v1.0/tenants/resolve")]
    [InlineData("/api/v1/subscriptions/plans")]
    [InlineData("/api/v1.0/subscriptions/plans")]
    [InlineData("/API/V1/Tenants/Register")]
    public async Task Tenant_less_endpoints_are_reachable_on_every_version_spelling(string path)
    {
        // The exclusion list previously held only "/api/v1.0/..." literals, so the documented
        // /api/v1 form fell through and answered 400 "Tenant subdomain is required" —
        // tenant sign-up was unreachable.
        var (context, resolver) = BuildContext(path);

        var reachedNext = await Invoke(context, resolver);

        Assert.True(reachedNext);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Empty(resolver.Requested);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/swagger/index.html")]
    [InlineData("/hubs/notifications")]
    [InlineData("/hangfire")]
    public async Task Infrastructure_endpoints_skip_tenant_resolution(string path)
    {
        var (context, resolver) = BuildContext(path);
        Assert.True(await Invoke(context, resolver));
        Assert.Empty(resolver.Requested);
    }

    [Fact]
    public async Task A_tenant_scoped_api_call_without_any_tenant_hint_is_rejected()
    {
        var (context, resolver) = BuildContext("/api/v1/users");

        var reachedNext = await Invoke(context, resolver);

        Assert.False(reachedNext);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task The_subdomain_header_resolves_the_tenant()
    {
        var (context, resolver) = BuildContext("/api/v1/auth/login", subdomainHeader: "acme");

        var reachedNext = await Invoke(context, resolver);

        Assert.True(reachedNext);
        Assert.Equal(["acme"], resolver.Requested);

        var tenantService = context.RequestServices.GetRequiredService<ICurrentTenantService>();
        Assert.Equal("acme", tenantService.Subdomain);
    }

    [Fact]
    public async Task An_unknown_tenant_is_rejected_rather_than_passed_through()
    {
        var (context, resolver) = BuildContext("/api/v1/auth/login", subdomainHeader: "does-not-exist");

        var reachedNext = await Invoke(context, resolver);

        Assert.False(reachedNext);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task A_host_subdomain_resolves_the_tenant()
    {
        var (context, resolver) = BuildContext("/api/v1/users", host: "acme.saasforge.com");

        Assert.True(await Invoke(context, resolver));
        Assert.Equal(["acme"], resolver.Requested);
    }

    [Theory]
    [InlineData("www.saasforge.com")]
    [InlineData("api.saasforge.com")]
    [InlineData("app.saasforge.com")]
    public async Task Infrastructure_host_labels_are_not_treated_as_tenants(string host)
    {
        var (context, resolver) = BuildContext("/api/v1/users", host: host);

        var reachedNext = await Invoke(context, resolver);

        Assert.False(reachedNext);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Empty(resolver.Requested);
    }
}
