using Microsoft.AspNetCore.Localization;

namespace Bit.Fabric.LandingPage.Server.Infrastructure.Services;

public sealed class LandingUrlCultureProvider : RequestCultureProvider
{
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        // A Blazor Server circuit talks over /_blazor, whose WebSocket request carries no Referer: the page that opens it
        // names its culture in the address (See App.razor)
        if (httpContext.Request.Path.StartsWithSegments("/_blazor"))
        {
            var circuitCulture = LandingCultures.Find(httpContext.Request.Query["culture"].ToString()) ?? LandingCultures.Default;

            return Task.FromResult<ProviderCultureResult?>(new(circuitCulture.Name));
        }

        var segments = (httpContext.Request.Path.Value ?? "/").Split('/', 3);

        // Without one in the address, the query, the cookie and the browser's languages decide (See UseLandingCultureUrls)
        return Task.FromResult(segments.Length > 1 && LandingCultures.Find(segments[1]) is { } culture ? new ProviderCultureResult(culture.Name) : null);
    }
}
