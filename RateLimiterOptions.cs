// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using Microsoft.AspNetCore.Http;

namespace Zaiets.RateLimiter;

/// <summary>
/// Options for the token bucket algorithm.
/// </summary>
public sealed class TokenBucketOptions
{
    /// <summary>Maximum number of tokens the bucket can hold. Defaults to 100.</summary>
    public int Capacity { get; set; } = 100;

    /// <summary>
    /// Number of tokens added per second. For example, <c>10.0</c> means one token every 100 ms.
    /// Defaults to 10.
    /// </summary>
    public double RefillRate { get; set; } = 10.0;

    /// <summary>
    /// When <c>true</c> the bucket starts full; when <c>false</c> it starts empty.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool StartFull { get; set; } = true;
}

/// <summary>
/// Options for the sliding window algorithm.
/// </summary>
public sealed class SlidingWindowOptions
{
    /// <summary>Maximum number of requests allowed within the window. Defaults to 100.</summary>
    public int PermitLimit { get; set; } = 100;

    /// <summary>Duration of the sliding window. Defaults to 1 minute.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// Options for the fixed window algorithm.
/// </summary>
public sealed class FixedWindowOptions
{
    /// <summary>Maximum number of requests allowed within the window. Defaults to 100.</summary>
    public int PermitLimit { get; set; } = 100;

    /// <summary>Duration of each discrete window. Defaults to 1 minute.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// When <c>true</c> the window start is aligned to wall-clock boundaries
    /// (e.g., every whole minute). When <c>false</c>, the window starts on the
    /// first request from each client. Defaults to <c>true</c>.
    /// </summary>
    public bool AlignToCalendar { get; set; } = true;
}

/// <summary>
/// Options for the distributed (IDistributedCache-backed) rate limiter.
/// </summary>
public sealed class DistributedRateLimiterOptions
{
    /// <summary>Maximum requests per window. Defaults to 100.</summary>
    public int PermitLimit { get; set; } = 100;

    /// <summary>Window duration. Defaults to 1 minute.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Cache key prefix to namespace entries. Defaults to <c>"rl"</c>.</summary>
    public string KeyPrefix { get; set; } = "rl";

    /// <summary>
    /// Maximum number of retries when an optimistic update conflicts.
    /// Increase for very high-concurrency scenarios. Defaults to 3.
    /// </summary>
    public int MaxRetries { get; set; } = 3;
}

/// <summary>
/// Options for the ASP.NET Core rate limiter middleware.
/// </summary>
public sealed class RateLimiterMiddlewareOptions
{
    /// <summary>Algorithm used for rate limiting. Defaults to <see cref="RateLimiterAlgorithm.TokenBucket"/>.</summary>
    public RateLimiterAlgorithm Algorithm { get; set; } = RateLimiterAlgorithm.TokenBucket;

    /// <summary>
    /// Delegate that extracts a client identifier from the HTTP context.
    /// Defaults to the remote IP address.
    /// </summary>
    public Func<HttpContext, string> ClientIdExtractor { get; set; } =
        ctx => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    /// <summary>
    /// Optional callback invoked when a request is rejected.
    /// When not set, the middleware writes a standard JSON 429 response.
    /// </summary>
    public Func<HttpContext, RateLimiterResult, Task>? OnRejected { get; set; }

    /// <summary>Whether to emit <c>X-RateLimit-*</c> headers on every response. Defaults to <c>true</c>.</summary>
    public bool EmitRateLimitHeaders { get; set; } = true;
}
