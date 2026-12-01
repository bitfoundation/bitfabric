using Microsoft.AspNetCore.Localization;

namespace Boilerplate.LandingPage.Server.Infrastructure.Services;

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

        var (culture, _) = LandingCultures.Split(httpContext.Request.Path.Value ?? "/");

        return Task.FromResult<ProviderCultureResult?>(new(culture.Name));
    }
}
