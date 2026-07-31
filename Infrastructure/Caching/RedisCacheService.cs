using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.Caching;

public class RedisCacheService : ICacheService
{
    private readonly IDistributedCache _cache;
    private readonly ILogger<RedisCacheService> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public RedisCacheService(IDistributedCache cache, ILogger<RedisCacheService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        try
        {
            var data = await _cache.GetStringAsync(key, ct);
            return data is null ? default : JsonSerializer.Deserialize<T>(data, JsonOptions);
        }
        catch (Exception ex) when (IsRedisConnectionError(ex))
        {
            _logger.LogWarning(ex, "Redis unavailable on GetAsync for key {Key}, falling back", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default)
    {
        try
        {
            var options = new DistributedCacheEntryOptions();
            if (expiry.HasValue)
                options.AbsoluteExpirationRelativeToNow = expiry;

            var json = JsonSerializer.Serialize(value, JsonOptions);
            await _cache.SetStringAsync(key, json, options, ct);
        }
        catch (Exception ex) when (IsRedisConnectionError(ex))
        {
            _logger.LogWarning(ex, "Redis unavailable on SetAsync for key {Key}, skipping cache write", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        try
        {
            await _cache.RemoveAsync(key, ct);
        }
        catch (Exception ex) when (IsRedisConnectionError(ex))
        {
            _logger.LogWarning(ex, "Redis unavailable on RemoveAsync for key {Key}, skipping", key);
        }
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        // Note: Redis implementation requires StackExchange.Redis directly for SCAN.
        // For distributed cache abstraction, this is a no-op placeholder.
        // In production, inject IConnectionMultiplexer and use server.Keys(pattern).
        return Task.CompletedTask;
    }

    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiry = null, CancellationToken ct = default)
    {
        var cached = await GetAsync<T>(key, ct);
        if (cached is not null)
            return cached;

        var value = await factory();
        if (value is not null)
            await SetAsync(key, value, expiry, ct);

        return value;
    }

    private static bool IsRedisConnectionError(Exception ex) =>
        ex is StackExchange.Redis.RedisConnectionException
        || ex is StackExchange.Redis.RedisTimeoutException
        || (ex.InnerException is StackExchange.Redis.RedisConnectionException);
}
