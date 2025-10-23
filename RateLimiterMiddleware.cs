// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Net.Mime;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Zaiets.RateLimiter;

/// <summary>
/// ASP.NET Core middleware that enforces rate limiting per client.
/// Resolves an <see cref="IRateLimiter"/> from the DI container, checks the
/// configured rate limit, and either passes the request downstream or responds
/// with <c>429 Too Many Requests</c>.
/// </summary>
public sealed class RateLimiterMiddleware
{
    private readonly RequestDelegate _next;
    private readonly RateLimiterMiddlewareOptions _options;
    private readonly ILogger<RateLimiterMiddleware> _logger;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public RateLimiterMiddleware(
        RequestDelegate next,
        RateLimiterMiddlewareOptions options,
        ILogger<RateLimiterMiddleware> logger)
    {
        _next = next;
        _options = options;
        _logger = logger;
    }

    /// <summary>Processes an HTTP request through the rate limiter.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var limiter = context.RequestServices.GetRequiredService<IRateLimiter>();
        var clientId = _options.ClientIdExtractor(context);

        RateLimiterResult result;
        try
        {
            result = await limiter.AcquireAsync(clientId, context.RequestAborted).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Rate limiter threw an unexpected exception for client {ClientId}; allowing request.", clientId);
            await _next(context).ConfigureAwait(false);
            return;
        }

        if (_options.EmitRateLimitHeaders)
            SetRateLimitHeaders(context.Response, result);

        if (result.IsAllowed)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        _logger.LogWarning(
            "Rate limit exceeded for client {ClientId}. RetryAfter={RetryAfterSeconds}s.",
            clientId,
            result.RetryAfter.TotalSeconds);

        if (_options.OnRejected is not null)
        {
            await _options.OnRejected(context, result).ConfigureAwait(false);
            return;
        }

        await WriteDefaultRejectionAsync(context, result).ConfigureAwait(false);
    }

    private static void SetRateLimitHeaders(HttpResponse response, RateLimiterResult result)
    {
        response.Headers["X-RateLimit-Limit"] = result.Limit.ToString();
        response.Headers["X-RateLimit-Remaining"] = result.Remaining.ToString();
        response.Headers["X-RateLimit-Reset"] = result.ResetAt.ToUnixTimeSeconds().ToString();

        if (!result.IsAllowed)
        {
            var retrySeconds = (int)Math.Ceiling(result.RetryAfter.TotalSeconds);
            response.Headers["Retry-After"] = retrySeconds.ToString();
        }
    }

    private static async Task WriteDefaultRejectionAsync(HttpContext context, RateLimiterResult result)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.ContentType = MediaTypeNames.Application.Json;

        var body = new
        {
            error = "Too Many Requests",
            message = result.Reason,
            retryAfterSeconds = (int)Math.Ceiling(result.RetryAfter.TotalSeconds),
            resetAt = result.ResetAt.ToString("O")
        };

        await context.Response.WriteAsync(
            JsonSerializer.Serialize(body, _jsonOptions),
            context.RequestAborted).ConfigureAwait(false);
    }
}
