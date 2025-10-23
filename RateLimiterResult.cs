// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.RateLimiter;

/// <summary>
/// Represents the outcome of a rate limit check, including headers suitable for
/// <c>X-RateLimit-*</c> and <c>Retry-After</c> HTTP responses.
/// </summary>
public sealed class RateLimiterResult
{
    /// <summary>Whether this request is permitted to proceed.</summary>
    public bool IsAllowed { get; init; }

    /// <summary>Number of permits remaining in the current window/bucket.</summary>
    public int Remaining { get; init; }

    /// <summary>Maximum permits allowed per window/bucket.</summary>
    public int Limit { get; init; }

    /// <summary>
    /// How long the caller should wait before retrying.
    /// Zero when <see cref="IsAllowed"/> is <c>true</c>.
    /// </summary>
    public TimeSpan RetryAfter { get; init; }

    /// <summary>UTC time at which the current window resets or the bucket refills to capacity.</summary>
    public DateTimeOffset ResetAt { get; init; }

    /// <summary>Optional human-readable reason for a denial (e.g., "Rate limit exceeded").</summary>
    public string? Reason { get; init; }

    /// <summary>The algorithm that produced this result.</summary>
    public RateLimiterAlgorithm Algorithm { get; init; }

    /// <summary>Creates an allowed result.</summary>
    public static RateLimiterResult Allow(
        int remaining,
        int limit,
        DateTimeOffset resetAt,
        RateLimiterAlgorithm algorithm = RateLimiterAlgorithm.TokenBucket) =>
        new()
        {
            IsAllowed = true,
            Remaining = remaining,
            Limit = limit,
            RetryAfter = TimeSpan.Zero,
            ResetAt = resetAt,
            Algorithm = algorithm
        };

    /// <summary>Creates a denied result.</summary>
    public static RateLimiterResult Deny(
        int limit,
        TimeSpan retryAfter,
        DateTimeOffset resetAt,
        RateLimiterAlgorithm algorithm = RateLimiterAlgorithm.TokenBucket,
        string? reason = null) =>
        new()
        {
            IsAllowed = false,
            Remaining = 0,
            Limit = limit,
            RetryAfter = retryAfter,
            ResetAt = resetAt,
            Algorithm = algorithm,
            Reason = reason ?? "Rate limit exceeded"
        };

    /// <inheritdoc />
    public override string ToString() =>
        IsAllowed
            ? $"Allowed — {Remaining}/{Limit} remaining, resets at {ResetAt:O}"
            : $"Denied — retry after {RetryAfter.TotalSeconds:F1}s, resets at {ResetAt:O}";
}
