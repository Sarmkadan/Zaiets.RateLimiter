// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Collections.Concurrent;

namespace Zaiets.RateLimiter;

/// <summary>
/// In-memory sliding window rate limiter. For each client, a queue of request
/// timestamps is maintained. On every call, timestamps outside the window are
/// discarded; if the remaining count is below the limit the request is allowed.
/// Thread-safe; suitable for single-node deployments.
/// </summary>
public sealed class SlidingWindowRateLimiter : IRateLimiter, IDisposable
{
    private readonly SlidingWindowOptions _options;
    private readonly ConcurrentDictionary<string, WindowState> _windows = new(StringComparer.Ordinal);

    public SlidingWindowRateLimiter(SlidingWindowOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.PermitLimit <= 0) throw new ArgumentOutOfRangeException(nameof(options), "PermitLimit must be positive.");
        if (options.Window <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(options), "Window must be positive.");
        _options = options;
    }

    /// <inheritdoc />
    public async Task<RateLimiterResult> AcquireAsync(string clientId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        var state = GetOrCreateWindow(clientId);

        await state.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var windowStart = now - _options.Window;

            Evict(state, windowStart);

            if (state.Timestamps.Count < _options.PermitLimit)
            {
                state.Timestamps.Enqueue(now.Ticks);
                var remaining = _options.PermitLimit - state.Timestamps.Count;
                var resetAt = state.Timestamps.Count > 0
                    ? new DateTimeOffset(state.Timestamps.Peek(), TimeSpan.Zero).Add(_options.Window)
                    : now.Add(_options.Window);
                return RateLimiterResult.Allow(remaining, _options.PermitLimit, resetAt, RateLimiterAlgorithm.SlidingWindow);
            }

            // Oldest request + window = time current window expires
            var oldestTicks = state.Timestamps.Peek();
            var retryAt = new DateTimeOffset(oldestTicks, TimeSpan.Zero).Add(_options.Window);
            var retryAfter = retryAt - now;
            if (retryAfter < TimeSpan.Zero) retryAfter = TimeSpan.Zero;

            return RateLimiterResult.Deny(_options.PermitLimit, retryAfter, retryAt, RateLimiterAlgorithm.SlidingWindow);
        }
        finally
        {
            state.Lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> IsAllowedAsync(string clientId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        var state = GetOrCreateWindow(clientId);

        await state.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Evict(state, DateTimeOffset.UtcNow - _options.Window);
            return state.Timestamps.Count < _options.PermitLimit;
        }
        finally
        {
            state.Lock.Release();
        }
    }

    /// <inheritdoc />
    public Task ResetAsync(string clientId, CancellationToken cancellationToken = default)
    {
        if (_windows.TryRemove(clientId, out var removed))
            removed.Lock.Dispose();
        return Task.CompletedTask;
    }

    private WindowState GetOrCreateWindow(string clientId) =>
        _windows.GetOrAdd(clientId, _ => new WindowState());

    private static void Evict(WindowState state, DateTimeOffset windowStart)
    {
        var cutoff = windowStart.Ticks;
        while (state.Timestamps.TryPeek(out var oldest) && oldest < cutoff)
            state.Timestamps.TryDequeue(out _);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var state in _windows.Values)
            state.Lock.Dispose();
        _windows.Clear();
    }

    private sealed class WindowState
    {
        // Ticks of each request timestamp; oldest at front.
        public readonly Queue<long> Timestamps = new();
        public readonly SemaphoreSlim Lock = new(1, 1);
    }
}
