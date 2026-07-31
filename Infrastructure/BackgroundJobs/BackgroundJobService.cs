using Hangfire;
using Microsoft.Extensions.Logging;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.BackgroundJobs;

public interface IBackgroundJobService
{
    string Enqueue<T>(System.Linq.Expressions.Expression<Func<T, Task>> methodCall);
    string Schedule<T>(System.Linq.Expressions.Expression<Func<T, Task>> methodCall, TimeSpan delay);
    void AddRecurring<T>(string jobId, System.Linq.Expressions.Expression<Func<T, Task>> methodCall, string cronExpression);
    void RemoveRecurring(string jobId);
}

public class HangfireJobService : IBackgroundJobService
{
    public string Enqueue<T>(System.Linq.Expressions.Expression<Func<T, Task>> methodCall)
        => BackgroundJob.Enqueue(methodCall);

    public string Schedule<T>(System.Linq.Expressions.Expression<Func<T, Task>> methodCall, TimeSpan delay)
        => BackgroundJob.Schedule(methodCall, delay);

    public void AddRecurring<T>(string jobId, System.Linq.Expressions.Expression<Func<T, Task>> methodCall, string cronExpression)
        => RecurringJob.AddOrUpdate(jobId, methodCall, cronExpression);

    public void RemoveRecurring(string jobId)
        => RecurringJob.RemoveIfExists(jobId);
}

/// <summary>
/// Sample recurring jobs that can be scheduled at startup.
/// </summary>
public class SystemJobs
{
    private readonly ILogger<SystemJobs> _logger;
    private readonly ICacheService _cacheService;

    public SystemJobs(ILogger<SystemJobs> logger, ICacheService cacheService)
    {
        _logger = logger;
        _cacheService = cacheService;
    }

    public Task CleanupExpiredTokensAsync()
    {
        _logger.LogInformation("Running expired token cleanup job");
        // Implementation: query tenant DBs and remove expired refresh tokens
        return Task.CompletedTask;
    }

    public Task CheckSubscriptionExpirationsAsync()
    {
        _logger.LogInformation("Running subscription expiration check");
        // Implementation: check for expiring trials/subscriptions and send notifications
        return Task.CompletedTask;
    }

    public Task GenerateUsageReportsAsync()
    {
        _logger.LogInformation("Running usage report generation");
        // Implementation: aggregate API usage per tenant for billing
        return Task.CompletedTask;
    }
}
