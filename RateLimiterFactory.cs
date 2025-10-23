// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using Microsoft.Extensions.Caching.Distributed;

namespace Zaiets.RateLimiter;

/// <summary>
/// Convenience factory for creating rate limiter instances without a DI container.
/// Useful in console apps, unit tests, and benchmarks.
/// </summary>
public static class RateLimiterFactory
{
    /// <summary>Creates a token bucket rate limiter with the given options.</summary>
    public static IRateLimiter CreateTokenBucket(Action<TokenBucketOptions>? configure = null)
    {
        var options = new TokenBucketOptions();
        configure?.Invoke(options);
        return new TokenBucketRateLimiter(options);
    }

    /// <summary>Creates a token bucket rate limiter with the given capacity and refill rate.</summary>
    /// <param name="capacity">Maximum tokens in the bucket.</param>
    /// <param name="refillRatePerSecond">Tokens added per second.</param>
    public static IRateLimiter CreateTokenBucket(int capacity, double refillRatePerSecond) =>
        new TokenBucketRateLimiter(new TokenBucketOptions
        {
            Capacity = capacity,
            RefillRate = refillRatePerSecond
        });

    /// <summary>Creates a sliding window rate limiter with the given options.</summary>
    public static IRateLimiter CreateSlidingWindow(Action<SlidingWindowOptions>? configure = null)
    {
        var options = new SlidingWindowOptions();
        configure?.Invoke(options);
        return new SlidingWindowRateLimiter(options);
    }

    /// <summary>Creates a sliding window rate limiter with the given limit and window.</summary>
    /// <param name="permitLimit">Max requests per window.</param>
    /// <param name="window">Window duration.</param>
    public static IRateLimiter CreateSlidingWindow(int permitLimit, TimeSpan window) =>
        new SlidingWindowRateLimiter(new SlidingWindowOptions
        {
            PermitLimit = permitLimit,
            Window = window
        });

    /// <summary>Creates a fixed window rate limiter with the given options.</summary>
    public static IRateLimiter CreateFixedWindow(Action<FixedWindowOptions>? configure = null)
    {
        var options = new FixedWindowOptions();
        configure?.Invoke(options);
        return new FixedWindowRateLimiter(options);
    }

    /// <summary>Creates a fixed window rate limiter with the given limit and window.</summary>
    /// <param name="permitLimit">Max requests per window.</param>
    /// <param name="window">Window duration.</param>
    public static IRateLimiter CreateFixedWindow(int permitLimit, TimeSpan window) =>
        new FixedWindowRateLimiter(new FixedWindowOptions
        {
            PermitLimit = permitLimit,
            Window = window
        });

    /// <summary>
    /// Creates a distributed fixed window rate limiter backed by the provided cache.
    /// </summary>
    /// <param name="cache">The distributed cache instance.</param>
    /// <param name="configure">Optional configuration delegate.</param>
    public static IRateLimiter CreateDistributed(
        IDistributedCache cache,
        Action<DistributedRateLimiterOptions>? configure = null)
    {
        var options = new DistributedRateLimiterOptions();
        configure?.Invoke(options);
        return new DistributedRateLimiter(cache, options);
    }
}
