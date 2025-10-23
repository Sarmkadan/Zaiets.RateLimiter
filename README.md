# Zaiets.RateLimiter

Token bucket, sliding window, and fixed window rate limiter for .NET 10.  
Per-client, distributed (IDistributedCache), and ASP.NET Core middleware — all in one package.

**Author:** Vladyslav Zaiets — [sarmkadan.com](https://sarmkadan.com)

---

## Installation

```bash
dotnet add package Zaiets.RateLimiter
```

---

## Algorithms at a glance

| Algorithm | Burst-friendly | Memory | Best for |
|---|---|---|---|
| **Token Bucket** | Yes | O(clients) | APIs that allow short bursts |
| **Sliding Window** | No | O(clients × rate) | Smooth, strict request rates |
| **Fixed Window** | Slight (window boundary) | O(clients) | Simple per-minute / per-hour caps |
| **Distributed** | No (fixed window) | Cache-backed | Multi-node / microservices |

---

## Quick start — standalone (no DI)

```csharp
using Zaiets.RateLimiter;

// Token bucket: 10 requests/second, burst up to 50
var limiter = RateLimiterFactory.CreateTokenBucket(capacity: 50, refillRatePerSecond: 10);

var result = await limiter.AcquireAsync("user-42");
if (result.IsAllowed)
{
    Console.WriteLine($"Allowed — {result.Remaining} remaining");
}
else
{
    Console.WriteLine($"Denied — retry after {result.RetryAfter.TotalSeconds:F1}s");
}
```

---

## ASP.NET Core middleware

### 1. Register + configure

```csharp
// Program.cs
using Zaiets.RateLimiter;

var builder = WebApplication.CreateBuilder(args);

// Choose one algorithm:
builder.Services.AddTokenBucketRateLimiter(opts =>
{
    opts.Capacity = 100;
    opts.RefillRate = 20; // tokens per second
});

// builder.Services.AddSlidingWindowRateLimiter(opts =>
// {
//     opts.PermitLimit = 60;
//     opts.Window = TimeSpan.FromMinutes(1);
// });

// builder.Services.AddFixedWindowRateLimiter(opts =>
// {
//     opts.PermitLimit = 1000;
//     opts.Window = TimeSpan.FromHours(1);
// });

var app = builder.Build();

app.UseZaietsRateLimiter(opts =>
{
    // Extract client ID from API key header, fall back to IP
    opts.ClientIdExtractor = ctx =>
        ctx.Request.Headers.TryGetValue("X-Api-Key", out var key)
            ? key.ToString()
            : ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    // Optional: customise the 429 response
    opts.OnRejected = async (ctx, result) =>
    {
        ctx.Response.StatusCode = 429;
        await ctx.Response.WriteAsJsonAsync(new
        {
            error = "Rate limit exceeded",
            retryAfterSeconds = (int)result.RetryAfter.TotalSeconds
        });
    };
});

app.MapGet("/api/data", () => "Hello!");
app.Run();
```

### 2. Response headers emitted automatically

```
X-RateLimit-Limit: 100
X-RateLimit-Remaining: 87
X-RateLimit-Reset: 1717200060
Retry-After: 42          ← only on 429
```

---

## Distributed rate limiting (multi-node)

Pair with any `IDistributedCache` provider — Redis is recommended for production.

```csharp
// Redis
builder.Services.AddStackExchangeRedisCache(opts =>
{
    opts.Configuration = "localhost:6379";
});

// In-memory (single-process testing)
// builder.Services.AddDistributedMemoryCache();

builder.Services.AddDistributedRateLimiter(opts =>
{
    opts.PermitLimit = 500;
    opts.Window = TimeSpan.FromMinutes(1);
    opts.KeyPrefix = "myapp:rl";
});
```

---

## Per-client token bucket — direct usage

```csharp
var limiter = new TokenBucketRateLimiter(new TokenBucketOptions
{
    Capacity = 20,
    RefillRate = 5, // 5 tokens/sec → 1 request per 200 ms sustained
    StartFull = true
});

// Per-user throttling
foreach (var userId in new[] { "alice", "bob", "alice" })
{
    var r = await limiter.AcquireAsync(userId);
    Console.WriteLine($"{userId}: {(r.IsAllowed ? "OK" : "DENIED")} — {r.Remaining}/{r.Limit}");
}
```

---

## Sliding window — direct usage

```csharp
var limiter = new SlidingWindowRateLimiter(new SlidingWindowOptions
{
    PermitLimit = 10,
    Window = TimeSpan.FromSeconds(30)
});

var result = await limiter.AcquireAsync("user-99");
// result.ResetAt → UTC time when the oldest request in the window falls off
```

---

## Fixed window — direct usage

```csharp
var limiter = new FixedWindowRateLimiter(new FixedWindowOptions
{
    PermitLimit = 1000,
    Window = TimeSpan.FromHours(1),
    AlignToCalendar = true  // resets at the top of each hour
});
```

---

## Checking without consuming a permit

```csharp
bool wouldBeAllowed = await limiter.IsAllowedAsync("client-id");
```

---

## Resetting a client

```csharp
await limiter.ResetAsync("client-id"); // clears all state for that client
```

---

## API reference

### `IRateLimiter`

| Method | Description |
|---|---|
| `AcquireAsync(clientId, ct)` | Checks the limit and consumes one permit if allowed. |
| `IsAllowedAsync(clientId, ct)` | Checks without consuming a permit (read-only). |
| `ResetAsync(clientId, ct)` | Removes all rate limit state for the given client. |

### `RateLimiterResult`

| Property | Type | Description |
|---|---|---|
| `IsAllowed` | `bool` | Whether this request may proceed. |
| `Remaining` | `int` | Permits left in the current window/bucket. |
| `Limit` | `int` | Total permit budget. |
| `RetryAfter` | `TimeSpan` | How long to wait before retrying (zero when allowed). |
| `ResetAt` | `DateTimeOffset` | UTC time the window/bucket resets. |
| `Reason` | `string?` | Human-readable denial reason. |
| `Algorithm` | `RateLimiterAlgorithm` | Algorithm that produced the result. |

### `RateLimiterFactory` (static)

```csharp
RateLimiterFactory.CreateTokenBucket(capacity, refillRatePerSecond)
RateLimiterFactory.CreateTokenBucket(configure)
RateLimiterFactory.CreateSlidingWindow(permitLimit, window)
RateLimiterFactory.CreateSlidingWindow(configure)
RateLimiterFactory.CreateFixedWindow(permitLimit, window)
RateLimiterFactory.CreateFixedWindow(configure)
RateLimiterFactory.CreateDistributed(cache, configure)
```

---

## License

MIT — see [LICENSE](LICENSE) for details.

Copyright (c) 2025 Vladyslav Zaiets
