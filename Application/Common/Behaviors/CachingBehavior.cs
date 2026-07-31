#nullable enable
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Interfaces;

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

        await cacheService.SetAsync(cacheableQuery.CacheKey, response, cacheableQuery.CacheDuration, cancellationToken);
        logger.LogDebug("Cached response for {CacheKey} with TTL {CacheDuration}", cacheableQuery.CacheKey, cacheableQuery.CacheDuration);

        return response;
    }
}
