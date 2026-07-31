#nullable enable
using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Application.Common.Behaviors;

public class PerformanceBehavior<TRequest, TResponse>(
    ILogger<PerformanceBehavior<TRequest, TResponse>> logger,
    ICurrentUserService currentUserService,
    ICurrentTenantService currentTenantService,
    IOptions<PerformanceSettings> performanceSettings)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly PerformanceSettings _settings = performanceSettings.Value;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var sw = Stopwatch.StartNew();

        var response = await next();

        sw.Stop();
        var elapsedMs = sw.ElapsedMilliseconds;

        if (elapsedMs > _settings.CriticalQueryThresholdMs)
        {
            logger.LogError("CRITICAL: Long running request {RequestName} ({ElapsedMs}ms) — TenantId: {TenantId}, UserId: {UserId}",
                requestName, elapsedMs, currentTenantService.TenantId, currentUserService.UserId);
        }
        else if (elapsedMs > _settings.SlowQueryThresholdMs)
        {
            logger.LogWarning("Slow request {RequestName} ({ElapsedMs}ms) — TenantId: {TenantId}, UserId: {UserId}",
                requestName, elapsedMs, currentTenantService.TenantId, currentUserService.UserId);
        }

        return response;
    }
}
