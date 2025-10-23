// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Zaiets.RateLimiter;

/// <summary>
/// Extension methods for registering rate limiters with the DI container
/// and adding the middleware to the ASP.NET Core pipeline.
/// </summary>
public static class ServiceCollectionExtensions
{
    // -------------------------------------------------------------------------
    // IServiceCollection extensions
    // -------------------------------------------------------------------------

    /// <summary>
    /// Registers a <see cref="TokenBucketRateLimiter"/> as the singleton <see cref="IRateLimiter"/>.
    /// </summary>
    public static IServiceCollection AddTokenBucketRateLimiter(
        this IServiceCollection services,
        Action<TokenBucketOptions>? configure = null)
    {
        var options = new TokenBucketOptions();
        configure?.Invoke(options);
        services.RemoveAll<IRateLimiter>();
        services.AddSingleton<IRateLimiter>(new TokenBucketRateLimiter(options));
        return services;
    }

    /// <summary>
    /// Registers a <see cref="SlidingWindowRateLimiter"/> as the singleton <see cref="IRateLimiter"/>.
    /// </summary>
    public static IServiceCollection AddSlidingWindowRateLimiter(
        this IServiceCollection services,
        Action<SlidingWindowOptions>? configure = null)
    {
        var options = new SlidingWindowOptions();
        configure?.Invoke(options);
        services.RemoveAll<IRateLimiter>();
        services.AddSingleton<IRateLimiter>(new SlidingWindowRateLimiter(options));
        return services;
    }

    /// <summary>
    /// Registers a <see cref="FixedWindowRateLimiter"/> as the singleton <see cref="IRateLimiter"/>.
    /// </summary>
    public static IServiceCollection AddFixedWindowRateLimiter(
        this IServiceCollection services,
        Action<FixedWindowOptions>? configure = null)
    {
        var options = new FixedWindowOptions();
        configure?.Invoke(options);
        services.RemoveAll<IRateLimiter>();
        services.AddSingleton<IRateLimiter>(new FixedWindowRateLimiter(options));
        return services;
    }

    /// <summary>
    /// Registers a <see cref="DistributedRateLimiter"/> as the singleton <see cref="IRateLimiter"/>.
    /// Requires an <see cref="IDistributedCache"/> to already be registered (e.g. via
    /// <c>services.AddStackExchangeRedisCache(...)</c> or <c>services.AddDistributedMemoryCache()</c>).
    /// </summary>
    public static IServiceCollection AddDistributedRateLimiter(
        this IServiceCollection services,
        Action<DistributedRateLimiterOptions>? configure = null)
    {
        var options = new DistributedRateLimiterOptions();
        configure?.Invoke(options);
        services.RemoveAll<IRateLimiter>();
        services.AddSingleton<IRateLimiter>(sp =>
            new DistributedRateLimiter(sp.GetRequiredService<IDistributedCache>(), options));
        return services;
    }

    /// <summary>
    /// Registers middleware options so <see cref="UseZaietsRateLimiter"/> can be called without arguments.
    /// </summary>
    public static IServiceCollection AddRateLimiterMiddleware(
        this IServiceCollection services,
        Action<RateLimiterMiddlewareOptions>? configure = null)
    {
        var options = new RateLimiterMiddlewareOptions();
        configure?.Invoke(options);
        services.TryAddSingleton(options);
        return services;
    }

    // -------------------------------------------------------------------------
    // IApplicationBuilder extensions
    // -------------------------------------------------------------------------

    /// <summary>
    /// Adds the rate limiter middleware to the ASP.NET Core pipeline using
    /// options previously registered via <see cref="AddRateLimiterMiddleware"/>.
    /// </summary>
    public static IApplicationBuilder UseZaietsRateLimiter(this IApplicationBuilder app)
    {
        var options = app.ApplicationServices.GetService<RateLimiterMiddlewareOptions>()
            ?? new RateLimiterMiddlewareOptions();
        return app.UseMiddleware<RateLimiterMiddleware>(options);
    }

    /// <summary>
    /// Adds the rate limiter middleware to the ASP.NET Core pipeline with inline configuration.
    /// </summary>
    public static IApplicationBuilder UseZaietsRateLimiter(
        this IApplicationBuilder app,
        Action<RateLimiterMiddlewareOptions> configure)
    {
        var options = new RateLimiterMiddlewareOptions();
        configure(options);
        return app.UseMiddleware<RateLimiterMiddleware>(options);
    }
}
