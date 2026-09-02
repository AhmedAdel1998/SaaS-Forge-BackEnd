using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SaaSForge.Application;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Auth.Commands;
using SaaSForge.Infrastructure;
using SaaSForge.Infrastructure.Authorization;
using SaaSForge.Persistence;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

/// <summary>
/// Builds the real container from the same registration methods Program.cs calls. A missing or
/// mis-scoped registration otherwise only shows up as a 500 on the first request that needs it.
/// </summary>
public class CompositionRootTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:MasterDatabase"] = "Server=localhost;Database=Test;Trusted_Connection=True;TrustServerCertificate=True",
            ["Jwt:Secret"] = TestJwt.Secret,
            ["Jwt:Issuer"] = "SaaSForge",
            ["Jwt:Audience"] = "SaaSForgeClient",
            ["Jwt:AccessTokenExpirationMinutes"] = "15",
            ["Jwt:RefreshTokenExpirationDays"] = "7",
            ["TenantDatabase:ConnectionStringTemplate"] = "Server=localhost;Database={DatabaseName};Trusted_Connection=True",
            ["TenantDatabase:DatabaseNamePrefix"] = "SaaSForge_Tenant_",
            ["Email:SmtpHost"] = "smtp.test",
            ["App:FrontendUrl"] = "https://app.test"
        };

        foreach (var (key, value) in overrides ?? [])
            settings[key] = value;

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddHttpContextAccessor();
        services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();

        services.AddApplicationServices();
        services.AddInfrastructureServices(configuration);
        services.AddPersistenceServices(configuration);

        // Supplied by the real host (Program.cs / WebApplicationBuilder), not by any
        // AddXServices method, so the test harness stands in for them.
        services.AddScoped<IRealtimeSender>(_ => new NoOpRealtimeSender());
        services.AddSingleton<IHostEnvironment>(new FakeHostEnvironment());

        // ValidateOnBuild would also eagerly validate ASP.NET framework services (routing,
        // authorization policy caching) that only come alive inside a real WebApplication host
        // and are irrelevant to whether our own registrations are wired correctly. Scope
        // validation still catches a captive-dependency mistake (a singleton depending on a
        // scoped service), which is the class of bug worth catching here.
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = false
        });
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "SaaSForge.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private sealed class NoOpRealtimeSender : IRealtimeSender
    {
        public Task SendToGroupAsync(string groupName, string method, object message, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    [Fact]
    public void The_container_builds()
    {
        using var provider = BuildProvider();
        Assert.NotNull(provider);
    }

    [Theory]
    [InlineData(typeof(ITokenService))]
    [InlineData(typeof(IPasswordHasher))]
    [InlineData(typeof(ICurrentUserService))]
    [InlineData(typeof(ICurrentTenantService))]
    [InlineData(typeof(ICacheService))]
    [InlineData(typeof(ICacheInvalidationService))]
    [InlineData(typeof(IEmailService))]
    [InlineData(typeof(IEmailTemplateService))]
    [InlineData(typeof(IFeatureFlagService))]
    [InlineData(typeof(IPaymentService))]
    [InlineData(typeof(IFileStorageService))]
    [InlineData(typeof(IMasterUnitOfWork))]
    [InlineData(typeof(ITenantUnitOfWork))]
    [InlineData(typeof(ITenantConnectionResolver))]
    [InlineData(typeof(ITenantDatabaseManager))]
    [InlineData(typeof(ISender))]
    [InlineData(typeof(MasterDbContext))]
    public void Every_service_the_request_pipeline_needs_can_be_resolved(Type serviceType)
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService(serviceType));
    }

    [Fact]
    public void The_cache_service_resolves_without_redis_configured()
    {
        // The Redis multiplexer is only registered when Redis is enabled; the cache service must
        // still construct (prefix invalidation degrades rather than failing to resolve).
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
        Assert.NotNull(cache);
    }

    [Fact]
    public void Permission_policies_are_registered_and_resolvable()
    {
        using var provider = BuildProvider();

        var policyProvider = provider.GetRequiredService<IAuthorizationPolicyProvider>();
        Assert.IsType<PermissionPolicyProvider>(policyProvider);

        Assert.Contains(
            provider.GetServices<IAuthorizationHandler>(),
            h => h is PermissionAuthorizationHandler);
    }

    [Fact]
    public void Every_mediatr_request_handler_can_be_constructed()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var applicationAssembly = typeof(LoginCommand).Assembly;
        var handlerInterface = typeof(IRequestHandler<,>);

        var handlerServices = applicationAssembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == handlerInterface))
            .Distinct()
            .ToList();

        Assert.NotEmpty(handlerServices);

        var failures = new List<string>();
        foreach (var service in handlerServices)
        {
            try
            {
                Assert.NotNull(scope.ServiceProvider.GetRequiredService(service));
            }
            catch (Exception ex)
            {
                failures.Add($"{service.Name}: {ex.Message}");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }
}
