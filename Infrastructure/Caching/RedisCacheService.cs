#nullable enable
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Interfaces;
using StackExchange.Redis;

namespace SaaSForge.Infrastructure.Caching;

public class RedisCacheService : ICacheService
{
    private readonly IDistributedCache _cache;
    private readonly IConnectionMultiplexer? _multiplexer;
    private readonly string _instanceName;
    private readonly ILogger<RedisCacheService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public RedisCacheService(
        IDistributedCache cache,
        IOptions<RedisSettings> redisSettings,
        ILogger<RedisCacheService> logger,
        IConnectionMultiplexer? multiplexer = null)
    {
        _cache = cache;
        _multiplexer = multiplexer;
        _instanceName = redisSettings.Value.InstanceName ?? string.Empty;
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
        catch (JsonException ex)
        {
            // A poisoned or schema-drifted entry must not fail the request; treat it as a miss.
            _logger.LogWarning(ex, "Discarding malformed cache entry for key {Key}", key);
            await RemoveAsync(key, ct);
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

    /// <summary>
    /// Removes every entry whose key starts with <paramref name="prefix"/>.
    /// </summary>
    /// <remarks>
    /// This used to be an unconditional no-op, so bulk invalidations (for example after a role's
    /// permissions changed) silently left stale entries in place until they expired. When a Redis
    /// multiplexer is available the keyspace is scanned; otherwise the caller is told plainly that
    /// prefix removal is unsupported rather than being given a false success.
    /// </remarks>
    public async Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        if (_multiplexer is null)
        {
            _logger.LogWarning(
                "Prefix invalidation for '{Prefix}' was skipped: no Redis connection is configured, " +
                "so affected entries expire on their own TTL.", prefix);
            return;
        }

        try
        {
            var pattern = $"{_instanceName}{prefix}*";

            foreach (var endpoint in _multiplexer.GetEndPoints())
            {
                var server = _multiplexer.GetServer(endpoint);
                if (!server.IsConnected || server.IsReplica)
                    continue;

                var database = _multiplexer.GetDatabase();
                await foreach (var key in server.KeysAsync(pattern: pattern, pageSize: 250).WithCancellation(ct))
                {
                    await database.KeyDeleteAsync(key);
                }
            }

            _logger.LogDebug("Removed cache entries matching prefix {Prefix}", prefix);
        }
        catch (Exception ex) when (IsRedisConnectionError(ex))
        {
            _logger.LogWarning(ex, "Redis unavailable on RemoveByPrefixAsync for prefix {Prefix}", prefix);
        }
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
        ex is RedisConnectionException
        || ex is RedisTimeoutException
        || ex.InnerException is RedisConnectionException;
}
