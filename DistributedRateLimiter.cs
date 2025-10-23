// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace Zaiets.RateLimiter;

/// <summary>
/// Fixed window rate limiter backed by <see cref="IDistributedCache"/>.
/// Works with any cache provider (Redis, SQL Server, in-memory, etc.).
/// <para>
/// Note on atomicity: <see cref="IDistributedCache"/> does not support atomic
/// increment operations. This implementation performs a non-atomic read-modify-write
/// and may over-count under extreme concurrency. For strict per-request accuracy at
/// high traffic, pair with a Redis provider that uses Lua EVAL atomic increments.
/// For most APIs this implementation provides acceptable accuracy.
/// </para>
/// </summary>
public sealed class DistributedRateLimiter : IRateLimiter
{
    private readonly IDistributedCache _cache;
    private readonly DistributedRateLimiterOptions _options;

    public DistributedRateLimiter(IDistributedCache cache, DistributedRateLimiterOptions options)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(options);
        if (options.PermitLimit <= 0) throw new ArgumentOutOfRangeException(nameof(options), "PermitLimit must be positive.");
        if (options.Window <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(options), "Window must be positive.");
        _cache = cache;
        _options = options;
    }

    /// <inheritdoc />
    public async Task<RateLimiterResult> AcquireAsync(string clientId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);

        var (key, resetAt) = BuildKey(clientId);
        var bytes = await _cache.GetAsync(key, cancellationToken).ConfigureAwait(false);
        var entry = Deserialize(bytes);

        if (entry.Count >= _options.PermitLimit)
        {
            var retryAfter = resetAt - DateTimeOffset.UtcNow;
            if (retryAfter < TimeSpan.Zero) retryAfter = TimeSpan.Zero;
            return RateLimiterResult.Deny(_options.PermitLimit, retryAfter, resetAt, RateLimiterAlgorithm.FixedWindow);
        }

        entry.Count++;
        await _cache.SetAsync(key, Serialize(entry), new DistributedCacheEntryOptions
        {
            AbsoluteExpiration = resetAt
        }, cancellationToken).ConfigureAwait(false);

        var remaining = _options.PermitLimit - entry.Count;
        return RateLimiterResult.Allow(remaining, _options.PermitLimit, resetAt, RateLimiterAlgorithm.FixedWindow);
    }

    /// <inheritdoc />
    public async Task<bool> IsAllowedAsync(string clientId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        var (key, _) = BuildKey(clientId);
        var bytes = await _cache.GetAsync(key, cancellationToken).ConfigureAwait(false);
        var entry = Deserialize(bytes);
        return entry.Count < _options.PermitLimit;
    }

    /// <inheritdoc />
    public async Task ResetAsync(string clientId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        var (key, _) = BuildKey(clientId);
        await _cache.RemoveAsync(key, cancellationToken).ConfigureAwait(false);
    }

    private (string Key, DateTimeOffset ResetAt) BuildKey(string clientId)
    {
        var now = DateTimeOffset.UtcNow;
        var windowTicks = _options.Window.Ticks;
        var windowIndex = now.Ticks / windowTicks;
        var resetAt = new DateTimeOffset(windowIndex * windowTicks, TimeSpan.Zero).Add(_options.Window);
        return ($"{_options.KeyPrefix}:{clientId}:{windowIndex}", resetAt);
    }

    private static WindowEntry Deserialize(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0) return new WindowEntry();
        try { return JsonSerializer.Deserialize<WindowEntry>(bytes) ?? new WindowEntry(); }
        catch { return new WindowEntry(); }
    }

    private static byte[] Serialize(WindowEntry entry) =>
        JsonSerializer.SerializeToUtf8Bytes(entry);

    private sealed class WindowEntry
    {
        public int Count { get; set; }
    }
}
