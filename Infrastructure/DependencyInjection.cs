using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Infrastructure.Authentication;
using SaaSForge.Infrastructure.Authorization;
using SaaSForge.Infrastructure.BackgroundJobs;
using SaaSForge.Infrastructure.Caching;
using SaaSForge.Infrastructure.Email;
using SaaSForge.Infrastructure.FeatureFlags;
using SaaSForge.Infrastructure.Payment;
using SaaSForge.Infrastructure.Services;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration bindings
        services.Configure<JwtSettings>(configuration.GetSection("Jwt"));
        services.Configure<EmailSettings>(configuration.GetSection("Email"));
        services.Configure<RedisSettings>(configuration.GetSection("Redis"));
        services.Configure<HangfireSettings>(configuration.GetSection("Hangfire"));
        services.Configure<CorsSettings>(configuration.GetSection("Cors"));
        services.Configure<PerformanceSettings>(configuration.GetSection("Performance"));
        services.Configure<AppSettingsConfig>(configuration.GetSection("App"));
        services.Configure<TenantDatabaseSettings>(configuration.GetSection("TenantDatabase"));
        services.Configure<PaymentSettings>(configuration.GetSection("Payment"));

        // Authentication
        var jwtSettings = configuration.GetSection("Jwt").Get<JwtSettings>()!;
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
                ValidateIssuer = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtSettings.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            // SignalR token extraction
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var accessToken = context.Request.Query["access_token"];
                    var path = context.HttpContext.Request.Path;
                    if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                    {
                        context.Token = accessToken;
                    }
                    return Task.CompletedTask;
                }
            };
        });

        // Permission-based authorization. Without these the permission claims baked into every
        // access token are never evaluated and [Authorize] degrades to "any signed-in user".
        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

        // Services
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<ICurrentTenantService, CurrentTenantService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();
        services.AddScoped<IPaymentService, NoOpPaymentService>();
        services.AddScoped<IEmailService, SmtpEmailService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ICacheInvalidationService, CacheInvalidationService>();
        services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<IEmailTemplateService, FileEmailTemplateService>();
        services.AddSingleton<IBackgroundJobService, HangfireJobService>();

        // Redis Cache
        var redisSettings = configuration.GetSection("Redis").Get<RedisSettings>();
        if (redisSettings is not null
            && redisSettings.EnableSignalRBackplane
            && !string.IsNullOrEmpty(redisSettings.ConnectionString))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisSettings.ConnectionString;
                options.InstanceName = redisSettings.InstanceName;
            });

            // Needed for keyspace scans; IDistributedCache alone cannot delete by prefix.
            services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(_ =>
                StackExchange.Redis.ConnectionMultiplexer.Connect(redisSettings.ConnectionString));
        }
        else
        {
            services.AddDistributedMemoryCache(); // Fallback for development
        }

        // Constructed explicitly so the Redis multiplexer stays genuinely optional: it is only
        // registered when Redis is configured, and prefix invalidation degrades without it.
        services.AddScoped<ICacheService>(sp => new RedisCacheService(
            sp.GetRequiredService<Microsoft.Extensions.Caching.Distributed.IDistributedCache>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<RedisSettings>>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<RedisCacheService>>(),
            sp.GetService<StackExchange.Redis.IConnectionMultiplexer>()));

        return services;
    }
}
