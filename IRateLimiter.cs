// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.RateLimiter;

/// <summary>
/// Contract for all rate limiter implementations.
/// </summary>
public interface IRateLimiter
{
    /// <summary>
    /// Attempts to acquire a permit for the specified client, consuming a token/slot.
    /// </summary>
    /// <param name="clientId">Unique identifier for the client (IP, API key, user ID, etc.).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A <see cref="RateLimiterResult"/> describing whether the request is allowed.</returns>
    Task<RateLimiterResult> AcquireAsync(string clientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks whether a request would be permitted without consuming a token/slot.
    /// </summary>
    Task<bool> IsAllowedAsync(string clientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears all state for the specified client, effectively resetting their rate limit.
    /// </summary>
    Task ResetAsync(string clientId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Selects the rate limiting algorithm used by the middleware or factory.
/// </summary>
public enum RateLimiterAlgorithm
{
    /// <summary>Tokens are added at a constant rate; bursts up to bucket capacity are allowed.</summary>
    TokenBucket,

    /// <summary>Requests are counted within a continuously moving time window.</summary>
    SlidingWindow,

    /// <summary>Requests are counted within discrete, non-overlapping time windows.</summary>
    FixedWindow
}
