// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Collections.Concurrent;

namespace Zaiets.RateLimiter;

/// <summary>
/// In-memory token bucket rate limiter. Each client gets an independent bucket.
/// Tokens accumulate at <see cref="TokenBucketOptions.RefillRate"/> tokens/second
/// up to <see cref="TokenBucketOptions.Capacity"/>. One token is consumed per request.
/// Thread-safe; suitable for single-node deployments.
/// </summary>
public sealed class TokenBucketRateLimiter : IRateLimiter, IDisposable
{
    private readonly TokenBucketOptions _options;
    private readonly ConcurrentDictionary<string, BucketState> _buckets = new(StringComparer.Ordinal);

    public TokenBucketRateLimiter(TokenBucketOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Capacity <= 0) throw new ArgumentOutOfRangeException(nameof(options), "Capacity must be positive.");
        if (options.RefillRate <= 0) throw new ArgumentOutOfRangeException(nameof(options), "RefillRate must be positive.");
        _options = options;
    }

    /// <inheritdoc />
    public async Task<RateLimiterResult> AcquireAsync(string clientId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        var bucket = GetOrCreateBucket(clientId);

        await bucket.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Refill(bucket);

            if (bucket.Tokens >= 1.0)
            {
                bucket.Tokens -= 1.0;
                var remaining = (int)Math.Floor(bucket.Tokens);
                var secondsToFull = (_options.Capacity - bucket.Tokens) / _options.RefillRate;
                var resetAt = DateTimeOffset.UtcNow.AddSeconds(secondsToFull);
                return RateLimiterResult.Allow(remaining, _options.Capacity, resetAt, RateLimiterAlgorithm.TokenBucket);
            }

            var secondsUntilToken = (1.0 - bucket.Tokens) / _options.RefillRate;
            var retryAfter = TimeSpan.FromSeconds(secondsUntilToken);
            return RateLimiterResult.Deny(
                _options.Capacity,
                retryAfter,
                DateTimeOffset.UtcNow.Add(retryAfter),
                RateLimiterAlgorithm.TokenBucket);
        }
        finally
        {
            bucket.Lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> IsAllowedAsync(string clientId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        var bucket = GetOrCreateBucket(clientId);

        await bucket.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Refill(bucket);
            return bucket.Tokens >= 1.0;
        }
        finally
        {
            bucket.Lock.Release();
        }
    }

    /// <inheritdoc />
    public Task ResetAsync(string clientId, CancellationToken cancellationToken = default)
    {
        if (_buckets.TryRemove(clientId, out var removed))
            removed.Lock.Dispose();
        return Task.CompletedTask;
    }

    private BucketState GetOrCreateBucket(string clientId) =>
        _buckets.GetOrAdd(clientId, _ => new BucketState
        {
            Tokens = _options.StartFull ? _options.Capacity : 0.0,
            LastRefillTicks = DateTimeOffset.UtcNow.Ticks
        });

    private void Refill(BucketState bucket)
    {
        var nowTicks = DateTimeOffset.UtcNow.Ticks;
        var elapsedSeconds = TimeSpan.FromTicks(nowTicks - bucket.LastRefillTicks).TotalSeconds;
        bucket.Tokens = Math.Min(_options.Capacity, bucket.Tokens + elapsedSeconds * _options.RefillRate);
        bucket.LastRefillTicks = nowTicks;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var bucket in _buckets.Values)
            bucket.Lock.Dispose();
        _buckets.Clear();
    }

    private sealed class BucketState
    {
        public double Tokens;
        public long LastRefillTicks;
        public readonly SemaphoreSlim Lock = new(1, 1);
    }
}
