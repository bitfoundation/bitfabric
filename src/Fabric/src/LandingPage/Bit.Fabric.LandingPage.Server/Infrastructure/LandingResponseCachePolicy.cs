using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Net.Http.Headers;

namespace Bit.Fabric.LandingPage.Server.Infrastructure;

/// <summary>
/// Keeps what carries a <see cref="LandingResponseCacheAttribute"/> - a page's class or a file's endpoint - in the output
/// cache and on the CDN's edge for its SharedMaxAge, and in the browser for its MaxAge, by its address: every page of the
/// landing page is the same for every visitor, and its address names its culture. A crawler and a benchmark get the page
/// without its scripts (See App.razor), which no shared cache keeps.
/// </summary>
public sealed class LandingResponseCachePolicy : IOutputCachePolicy
{
    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        var request = context.HttpContext.Request;

        if (Attribute(context.HttpContext) is not { } attribute
            || (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)) is false)
            return ValueTask.CompletedTask;

        var sharedCache = attribute.SharedMaxAge > 0 && (request.IsCrawlerClient() || request.IsLightHouseRequest()) is false;

        context.EnableOutputCaching = sharedCache;
        context.AllowCacheLookup = sharedCache;
        context.AllowCacheStorage = sharedCache;
        context.AllowLocking = true;
        context.ResponseExpirationTimeSpan = TimeSpan.FromSeconds(Math.Max(attribute.SharedMaxAge, 1));
        context.CacheVaryByRules.QueryKeys = "*";
        context.CacheVaryByRules.VaryByHost = true;

        var response = context.HttpContext.Response;
        response.OnStarting(() =>
        {
            if (response.StatusCode is StatusCodes.Status200OK && response.GetTypedHeaders().CacheControl is null)
            {
                response.GetTypedHeaders().CacheControl = sharedCache
                    ? new() { Public = true, MaxAge = TimeSpan.FromSeconds(attribute.MaxAge), SharedMaxAge = TimeSpan.FromSeconds(attribute.SharedMaxAge) }
                    : new() { Private = true, MaxAge = TimeSpan.Zero };
            }

            return Task.CompletedTask;
        });

        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellation) => ValueTask.CompletedTask;

    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        var response = context.HttpContext.Response;

        // Only a page whole and the same for everyone: no redirect, no error and no cookie
        if (response.StatusCode is not StatusCodes.Status200OK || response.Headers.ContainsKey(HeaderNames.SetCookie))
        {
            context.AllowCacheStorage = false;
        }

        return ValueTask.CompletedTask;
    }

    private static LandingResponseCacheAttribute? Attribute(HttpContext context)
    {
        var metadata = context.GetEndpoint()?.Metadata;

        return metadata?.GetMetadata<LandingResponseCacheAttribute>()
            ?? metadata?.GetMetadata<ComponentTypeMetadata>()?.Type.GetCustomAttributes(typeof(LandingResponseCacheAttribute), inherit: true).OfType<LandingResponseCacheAttribute>().FirstOrDefault();
    }
}
