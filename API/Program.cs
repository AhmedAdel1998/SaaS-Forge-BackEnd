using System.Threading.RateLimiting;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Api.Hubs;
using SaaSForge.Api.Middleware;
using SaaSForge.Application;
using SaaSForge.Infrastructure;
using SaaSForge.Infrastructure.BackgroundJobs;
using SaaSForge.Persistence;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Constants;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    ValidateProductionConfiguration(builder.Configuration, builder.Environment);

    // ── Serilog ──────────────────────────────────────────────────────────────
    builder.Host.UseSerilog((context, loggerConfig) =>
        loggerConfig.ReadFrom.Configuration(context.Configuration));

    // ── Layer DI Registration ────────────────────────────────────────────────
    builder.Services.AddApplicationServices();
    builder.Services.AddInfrastructureServices(builder.Configuration);
    builder.Services.AddPersistenceServices(builder.Configuration);

    // ── Controllers ──────────────────────────────────────────────────────────
    builder.Services.AddControllers();
    builder.Services.AddHttpContextAccessor();

    // ── API-layer service registrations ──────────────────────────────────────
    builder.Services.AddScoped<SaaSForge.Application.Common.Interfaces.IRealtimeSender, SaaSForge.Api.Services.SignalRRealtimeSender>();

    // ── API Versioning ───────────────────────────────────────────────────────
    builder.Services.AddApiVersioning(options =>
    {
        options.DefaultApiVersion = new Asp.Versioning.ApiVersion(1, 0);
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions = true;
    }).AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";
        options.SubstituteApiVersionInUrl = true;
    });

    // ── Swagger ──────────────────────────────────────────────────────────────
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
        {
            Title = "SaaS Forge API",
            Version = "v1",
            Description = "Multi-tenant SaaS Backend API"
        });

        c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = Microsoft.OpenApi.Models.ParameterLocation.Header,
            Description = "Enter your JWT token"
        });

        c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
        {
            {
                new Microsoft.OpenApi.Models.OpenApiSecurityScheme
                {
                    Reference = new Microsoft.OpenApi.Models.OpenApiReference
                    {
                        Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    });

    // ── SignalR ───────────────────────────────────────────────────────────────
    var signalRBuilder = builder.Services.AddSignalR(options =>
    {
        options.MaximumReceiveMessageSize = 32 * 1024; // 32 KB
        options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
        options.EnableDetailedErrors = builder.Environment.IsDevelopment();
    });

    var redisSignalR = builder.Configuration.GetSection("Redis").Get<RedisSettings>();
    if (redisSignalR is not null && redisSignalR.EnableSignalRBackplane && !string.IsNullOrEmpty(redisSignalR.ConnectionString))
    {
        signalRBuilder.AddStackExchangeRedis(redisSignalR.ConnectionString, options =>
        {
            options.Configuration.ChannelPrefix = new StackExchange.Redis.RedisChannel("SaaSForge", StackExchange.Redis.RedisChannel.PatternMode.Literal);
        });
    }

    // ── Rate Limiting (native .NET) ─────────────────────────────────────────
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // Named policies must be partitioned per caller. A plain AddFixedWindowLimiter creates a
        // single bucket shared by every client, which would throttle the whole API to one quota.
        options.AddPolicy("fixed", context => RateLimitPartition.GetFixedWindowLimiter(
            ClientPartitionKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 10
            }));

        // Credential endpoints get a tight per-IP budget so password guessing is expensive.
        options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
            ClientPartitionKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(
                ClientPartitionKey(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 200,
                    Window = TimeSpan.FromMinutes(1)
                }));

        options.OnRejected = async (context, token) =>
        {
            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.HttpContext.Response.ContentType = "application/json";
            await context.HttpContext.Response.WriteAsJsonAsync(
                new { success = false, error = "Too many requests. Please retry shortly." }, token);
        };
    });

    // ── Response Compression ─────────────────────────────────────────────────
    builder.Services.AddResponseCompression(options =>
    {
        options.EnableForHttps = true;
        options.Providers.Add<BrotliCompressionProvider>();
        options.Providers.Add<GzipCompressionProvider>();
    });

    // ── Hangfire ──────────────────────────────────────────────────────────────
    var hangfireConnStr = builder.Configuration.GetConnectionString(AppConstants.HangfireConnectionName)
        ?? builder.Configuration.GetConnectionString(AppConstants.MasterDbConnectionName);

    if (!string.IsNullOrEmpty(hangfireConnStr))
    {
        builder.Services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(hangfireConnStr, new SqlServerStorageOptions
            {
                CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                QueuePollInterval = TimeSpan.FromSeconds(15),
                UseRecommendedIsolationLevel = true,
                DisableGlobalLocks = true
            }));

        builder.Services.AddHangfireServer();
    }

    // ── Health Checks ────────────────────────────────────────────────────────
    var healthBuilder = builder.Services.AddHealthChecks();

    var masterConn = builder.Configuration.GetConnectionString(AppConstants.MasterDbConnectionName);
    if (!string.IsNullOrEmpty(masterConn))
    {
        healthBuilder.AddSqlServer(masterConn, name: "master-db");
    }

    var redisHealth = builder.Configuration.GetSection("Redis").Get<RedisSettings>();
    if (redisHealth is not null && redisHealth.EnableSignalRBackplane && !string.IsNullOrEmpty(redisHealth.ConnectionString))
    {
        healthBuilder.AddRedis(redisHealth.ConnectionString, name: "redis");
    }

    // ── CORS ─────────────────────────────────────────────────────────────────
    var corsSettings = builder.Configuration.GetSection("Cors").Get<CorsSettings>();
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("Default", policy =>
        {
            var origins = corsSettings?.AllowedOrigins
                ?? builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
                ?? ["http://localhost:3000"];

            policy.WithOrigins(origins)
                .AllowAnyHeader()
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
                .AllowCredentials()
                .WithExposedHeaders(AppConstants.Headers.CorrelationId, AppConstants.Headers.RequestId, AppConstants.Headers.Pagination);
        });
    });

    // ═══════════════════════════════════════════════════════════════════════════
    var app = builder.Build();
    // ═══════════════════════════════════════════════════════════════════════════

    // ── Middleware Pipeline (ORDER MATTERS) ───────────────────────────────────

    // Behind a reverse proxy the connection address is the proxy's, which would collapse every
    // client into a single rate-limit partition. Only enabled with an explicit proxy allowlist.
    var forwardedProxies = builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
    if (builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled") && forwardedProxies.Length > 0)
    {
        var forwardedOptions = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        };
        forwardedOptions.KnownProxies.Clear();
        forwardedOptions.KnownNetworks.Clear();
        foreach (var proxy in forwardedProxies)
        {
            if (System.Net.IPAddress.TryParse(proxy, out var address))
                forwardedOptions.KnownProxies.Add(address);
        }
        app.UseForwardedHeaders(forwardedOptions);
    }

    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseMiddleware<GlobalExceptionMiddleware>();

    app.UseResponseCompression();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "SaaS Forge v1"));
    }

    var httpsPort = app.Configuration["ASPNETCORE_HTTPS_PORT"] ?? Environment.GetEnvironmentVariable("ASPNETCORE_HTTPS_PORT");
    if (!string.IsNullOrWhiteSpace(httpsPort))
    {
        app.UseHttpsRedirection();
    }
    app.UseCors("Default");

    app.UseRateLimiter();

    app.UseAuthentication();
    app.UseMiddleware<JwtBlacklistMiddleware>();
    app.UseMiddleware<TenantResolutionMiddleware>(); // After auth, before authorization
    app.UseAuthorization();

    // ── Endpoints ────────────────────────────────────────────────────────────
    app.MapControllers().RequireRateLimiting("fixed");
    app.MapHub<NotificationHub>("/hubs/notifications");
    app.MapHealthChecks("/health");

    if (!string.IsNullOrEmpty(hangfireConnStr))
    {
        app.MapHangfireDashboard("/hangfire", new DashboardOptions
        {
            Authorization = [new HangfireDashboardAuthFilter()]
        });
    }

    // ── Auto-migrate Master DB ───────────────────────────────────────────────
    using (var scope = app.Services.CreateScope())
    {
        var masterDb = scope.ServiceProvider.GetRequiredService<MasterDbContext>();
        await masterDb.Database.MigrateAsync();
    }

    // ── Schedule Recurring Jobs ──────────────────────────────────────────────
    if (!string.IsNullOrEmpty(hangfireConnStr))
    {
        var jobService = app.Services.GetRequiredService<IBackgroundJobService>();
        jobService.AddRecurring<SystemJobs>("cleanup-expired-tokens",
            j => j.CleanupExpiredTokensAsync(), "0 */6 * * *"); // Every 6 hours
        jobService.AddRecurring<SystemJobs>("check-subscription-expirations",
            j => j.CheckSubscriptionExpirationsAsync(), "0 8 * * *"); // Daily at 8 AM
        jobService.AddRecurring<SystemJobs>("generate-usage-reports",
            j => j.GenerateUsageReportsAsync(), "0 0 1 * *"); // Monthly
    }

    Log.Information("SaaS Forge API starting on {Environment}", app.Environment.EnvironmentName);
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");

    // Exit non-zero so container orchestrators and CI treat a failed start (bad configuration,
    // unreachable database) as a failure instead of a clean shutdown.
    Environment.ExitCode = 1;
}
finally
{
    Log.CloseAndFlush();
}

// Partitions rate limits by the caller's IP. Deliberately reads the connection address rather
// than X-Forwarded-For directly: that header is attacker-controlled, and rotating it would let a
// client bypass the limiter entirely. Behind a proxy, UseForwardedHeaders (enabled via
// ForwardedHeaders:Enabled with an explicit KnownProxies list) rewrites RemoteIpAddress first.
static string ClientPartitionKey(HttpContext context)
    => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

static void ValidateProductionConfiguration(IConfiguration configuration, IWebHostEnvironment environment)
{
    if (!environment.IsProduction())
    {
        return;
    }

    var errors = new List<string>();

    var jwtSecret = configuration["Jwt:Secret"];
    if (string.IsNullOrWhiteSpace(jwtSecret)
        || jwtSecret.Contains("REPLACE_WITH", StringComparison.OrdinalIgnoreCase)
        || jwtSecret.Length < 64)
    {
        errors.Add("Jwt:Secret must be a real production secret with at least 64 characters.");
    }

    var allowedOrigins = configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
    if (allowedOrigins.Length == 0
        || allowedOrigins.Any(origin => origin.Contains("localhost", StringComparison.OrdinalIgnoreCase)))
    {
        errors.Add("AllowedOrigins must contain production origins only.");
    }

    var smtpHost = configuration["Email:SmtpHost"];
    if (string.IsNullOrWhiteSpace(smtpHost)
        || smtpHost.Equals("smtp.example.com", StringComparison.OrdinalIgnoreCase))
    {
        errors.Add("Email:SmtpHost must be configured for production.");
    }

    if (string.IsNullOrWhiteSpace(configuration["Email:SmtpUsername"])
        || string.IsNullOrWhiteSpace(configuration["Email:SmtpPassword"]))
    {
        errors.Add("Email SMTP credentials must be configured for production.");
    }

    if (string.IsNullOrWhiteSpace(configuration["Hangfire:Password"]))
    {
        errors.Add("Hangfire:Password must be configured for production.");
    }

    var masterConnection = configuration.GetConnectionString(AppConstants.MasterDbConnectionName);
    if (string.IsNullOrWhiteSpace(masterConnection)
        || masterConnection.Contains("Server=.;", StringComparison.OrdinalIgnoreCase)
        || masterConnection.Contains("localhost", StringComparison.OrdinalIgnoreCase))
    {
        errors.Add("Production MasterDatabase connection string must not use a local SQL Server host.");
    }

    var tenantDatabaseTemplate = configuration["TenantDatabase:ConnectionStringTemplate"];
    if (string.IsNullOrWhiteSpace(tenantDatabaseTemplate)
        || !tenantDatabaseTemplate.Contains("{DatabaseName}", StringComparison.OrdinalIgnoreCase)
        || tenantDatabaseTemplate.Contains("Server=.;", StringComparison.OrdinalIgnoreCase)
        || tenantDatabaseTemplate.Contains("localhost", StringComparison.OrdinalIgnoreCase))
    {
        errors.Add("TenantDatabase:ConnectionStringTemplate must use a production database host and include {DatabaseName}.");
    }

    var paymentProvider = configuration["Payment:Provider"];
    if (string.IsNullOrWhiteSpace(paymentProvider)
        || paymentProvider.Equals("NoOp", StringComparison.OrdinalIgnoreCase))
    {
        errors.Add("Payment:Provider must be set to Disabled or backed by a real registered provider for production.");
    }
    else if (!paymentProvider.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
    {
        errors.Add("This build only registers the no-op payment service. Add a real payment provider implementation before setting Payment:Provider to " + paymentProvider + ".");
    }

    if (errors.Count > 0)
    {
        throw new InvalidOperationException("Invalid production configuration: " + string.Join(" ", errors));
    }
}

/// <summary>
/// Hangfire dashboard authorization filter
/// </summary>
public class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        // In production, check for admin role
        return httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole(AppConstants.Roles.SuperAdmin);
    }
}
