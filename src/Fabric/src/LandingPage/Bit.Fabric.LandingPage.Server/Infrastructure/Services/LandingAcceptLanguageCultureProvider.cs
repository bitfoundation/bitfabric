// [mirror] the closest language to what the browser asks for - keep in sync with:
// - src/Server/Bit.Fabric.Server.Shared/Infrastructure/Services/AppAcceptLanguageRequestCultureProvider.cs
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Primitives;

namespace Bit.Fabric.LandingPage.Server.Infrastructure.Services;

/// <summary>
/// The built-in provider takes the browser's languages as they are, so one that asks for <c>fa</c> or <c>de-AT</c> would
/// get English.
/// </summary>
public sealed class LandingAcceptLanguageCultureProvider : AcceptLanguageHeaderRequestCultureProvider
{
    public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var result = await base.DetermineProviderCultureResult(httpContext);

        return result is null ? null : new ProviderCultureResult([.. result.Cultures.Select(Closest)], [.. result.UICultures.Select(Closest)]);
    }

    private static StringSegment Closest(StringSegment culture) => LandingCultures.FindClosest(culture.Value) is { } closest ? closest.Name : culture;
}
