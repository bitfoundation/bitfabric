// [mirror] the closest language to what the browser asks for - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Server/Infrastructure/Services/LandingAcceptLanguageCultureProvider.cs
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Primitives;

namespace Bit.Fabric.Server.Shared.Infrastructure.Services;

/// <summary>
/// The built-in provider takes the browser's languages as they are, and the middleware then tries only their parents, so a
/// browser that asks for <c>fa</c> or <c>de-AT</c> alone would never get <c>fa-IR</c> or <c>de-DE</c>. This one answers with
/// the closest culture the app has.
/// </summary>
public class AppAcceptLanguageRequestCultureProvider : AcceptLanguageHeaderRequestCultureProvider
{
    public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var result = await base.DetermineProviderCultureResult(httpContext);

        return result is null ? null : new ProviderCultureResult([.. result.Cultures.Select(Closest)], [.. result.UICultures.Select(Closest)]);
    }

    private static StringSegment Closest(StringSegment culture) => CultureInfoManager.GetClosestCulture(culture.Value) is { } closest ? closest.Name : culture;
}
