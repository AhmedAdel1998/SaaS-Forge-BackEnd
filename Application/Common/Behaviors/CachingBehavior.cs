#nullable enable
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Common.Behaviors;

public class CachingBehavior<TRequest, TResponse>(
    ICacheService cacheService,
    ILogger<CachingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not ICacheableQuery cacheableQuery || cacheableQuery.BypassCache)
            return await next();

        var cachedResponse = await cacheService.GetAsync<TResponse>(cacheableQuery.CacheKey, cancellationToken);
        if (cachedResponse is not null)
        {
            logger.LogDebug("Cache hit for {CacheKey}", cacheableQuery.CacheKey);
            return cachedResponse;
        }

        var response = await next();

        // Never cache a failure: a transient 404 or 409 would otherwise be replayed to every
        // caller for the whole TTL.
        if (IsFailure(response))
            return response;

        await cacheService.SetAsync(cacheableQuery.CacheKey, response, cacheableQuery.CacheDuration, cancellationToken);
        logger.LogDebug("Cached response for {CacheKey} with TTL {CacheDuration}", cacheableQuery.CacheKey, cacheableQuery.CacheDuration);

        return response;
    }

    private static bool IsFailure(TResponse? response)
    {
        if (response is null)
            return true;

        if (response is Result nonGeneric)
            return !nonGeneric.IsSuccess;

        // Result<T> is generic, so it cannot be matched by a single closed type.
        var type = response.GetType();
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Result<>))
            return type.GetProperty(nameof(Result.IsSuccess))?.GetValue(response) is false;

        return false;
    }
}
