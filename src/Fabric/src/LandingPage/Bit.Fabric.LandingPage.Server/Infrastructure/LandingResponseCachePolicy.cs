using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Primitives;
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
        context.CacheVaryByRules.QueryKeys = attribute.VaryByQuery ? "*" : StringValues.Empty;
        context.CacheVaryByRules.VaryByHost = true;

        var response = context.HttpContext.Response;
        var keptPage = sharedCache && context.HttpContext.IsBlazorPageContext();
        response.OnStarting(() =>
        {
            if (context.HttpContext.IsIncomplete())
            {
                response.GetTypedHeaders().CacheControl = new() { NoStore = true, Private = true };

                // A text copy isn't made from a page with something missing
                if (request.Headers.UserAgent == PageMarkdown.UserAgent)
                {
                    response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                }

                return Task.CompletedTask;
            }

            // Blazor writes no-cache, no-store on a page with a Server or Auto component, for a circuit ticket that would
            // expire 5 minutes after the page is rendered; this site's don't (See NonExpiringCircuitTickets).
            if (response.StatusCode is StatusCodes.Status200OK && (keptPage || response.GetTypedHeaders().CacheControl is null))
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

        // Only a page whole and the same for everyone: nothing missing, no redirect, no error and no cookie
        if (context.HttpContext.IsIncomplete() || response.StatusCode is not StatusCodes.Status200OK || response.Headers.ContainsKey(HeaderNames.SetCookie))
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
