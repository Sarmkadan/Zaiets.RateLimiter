// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Collections.Concurrent;

namespace Zaiets.RateLimiter;

/// <summary>
/// In-memory fixed window rate limiter. Requests are counted within discrete,
/// non-overlapping windows. When <see cref="FixedWindowOptions.AlignToCalendar"/>
/// is <c>true</c>, windows are aligned to UTC wall-clock boundaries (e.g. every
/// whole minute). Otherwise each client's window starts on their first request.
/// Thread-safe; suitable for single-node deployments.
/// </summary>
public sealed class FixedWindowRateLimiter : IRateLimiter, IDisposable
{
    private readonly FixedWindowOptions _options;
    private readonly ConcurrentDictionary<string, WindowCounter> _counters = new(StringComparer.Ordinal);

    public FixedWindowRateLimiter(FixedWindowOptions options)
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
        var counter = _counters.GetOrAdd(clientId, _ => new WindowCounter());

        await counter.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var windowKey = GetWindowKey(now);

            if (counter.WindowKey != windowKey)
            {
                counter.WindowKey = windowKey;
                counter.Count = 0;
                counter.WindowStart = _options.AlignToCalendar ? GetWindowStart(now) : now;
            }

            var resetAt = counter.WindowStart.Add(_options.Window);

            if (counter.Count < _options.PermitLimit)
            {
                counter.Count++;
                var remaining = _options.PermitLimit - counter.Count;
                return RateLimiterResult.Allow(remaining, _options.PermitLimit, resetAt, RateLimiterAlgorithm.FixedWindow);
            }

            var retryAfter = resetAt - now;
            if (retryAfter < TimeSpan.Zero) retryAfter = TimeSpan.Zero;
            return RateLimiterResult.Deny(_options.PermitLimit, retryAfter, resetAt, RateLimiterAlgorithm.FixedWindow);
        }
        finally
        {
            counter.Lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> IsAllowedAsync(string clientId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        var counter = _counters.GetOrAdd(clientId, _ => new WindowCounter());

        await counter.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var windowKey = GetWindowKey(now);
            if (counter.WindowKey != windowKey) return true;
            return counter.Count < _options.PermitLimit;
        }
        finally
        {
            counter.Lock.Release();
        }
    }

    /// <inheritdoc />
    public Task ResetAsync(string clientId, CancellationToken cancellationToken = default)
    {
        if (_counters.TryRemove(clientId, out var removed))
            removed.Lock.Dispose();
        return Task.CompletedTask;
    }

    private long GetWindowKey(DateTimeOffset now)
    {
        if (!_options.AlignToCalendar) return 0; // per-client start; key is managed by WindowStart
        return now.Ticks / _options.Window.Ticks;
    }

    private DateTimeOffset GetWindowStart(DateTimeOffset now)
    {
        var windowTicks = _options.Window.Ticks;
        var aligned = now.Ticks / windowTicks * windowTicks;
        return new DateTimeOffset(aligned, TimeSpan.Zero);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var c in _counters.Values)
            c.Lock.Dispose();
        _counters.Clear();
    }

    private sealed class WindowCounter
    {
        public long WindowKey;
        public int Count;
        public DateTimeOffset WindowStart;
        public readonly SemaphoreSlim Lock = new(1, 1);
    }
}
