using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// bitfabric.co/about: what the name means (the brand story: the warp is ready, you weave the weft), the principles
/// bit Fabric is built on (bitfabric-internal/specs/product.md, Design principles), who makes it, and the ways on to /trust,
/// /pricing and the terms. Nothing on it names the technology underneath: what an installed app tells of itself is on that
/// app's own About page.
/// </summary>
public partial class AboutBitFabric
{
    private static string GetStartedUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject);

    private static string TrustUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Trust);

    private static string PricingUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Pricing);

    private static string TermsUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Terms);

    /// <summary>The warp, the weft and the fabric.</summary>
    private AppHomeTile[] Story =>
    [
        new(BitIconName.ShowGrid, Localizer[nameof(LandingStrings.AboutWarpTitle)], Localizer[nameof(LandingStrings.AboutWarpText)]),
        new(BitIconName.Lightbulb, Localizer[nameof(LandingStrings.AboutWeftTitle)], Localizer[nameof(LandingStrings.AboutWeftText)]),
        new(BitIconName.VerifiedBrand, Localizer[nameof(LandingStrings.AboutFabricTitle)], Localizer[nameof(LandingStrings.AboutFabricText)])
    ];

    /// <summary>The Design principles of bitfabric-internal/specs/product.md, in its order, each said for someone who doesn't build software.</summary>
    private AppHomeTile[] Principles =>
    [
        new(BitIconName.Home, Localizer[nameof(LandingStrings.AboutPrincipleYoursTitle)], Localizer[nameof(LandingStrings.AboutPrincipleYoursText)]),
        new(BitIconName.Preview, Localizer[nameof(LandingStrings.AboutPrincipleProductFirstTitle)], Localizer[nameof(LandingStrings.AboutPrincipleProductFirstText)]),
        new(BitIconName.TimelineProgress, Localizer[nameof(LandingStrings.AboutPrincipleQuietTitle)], Localizer[nameof(LandingStrings.AboutPrincipleQuietText)]),
        new(BitIconName.Info, Localizer[nameof(LandingStrings.AboutPrincipleExplainTitle)], Localizer[nameof(LandingStrings.AboutPrincipleExplainText)]),
        new(BitIconName.Chat, Localizer[nameof(LandingStrings.AboutPrincipleWordsTitle)], Localizer[nameof(LandingStrings.AboutPrincipleWordsText)]),
        new(BitIconName.FieldReadOnly, Localizer[nameof(LandingStrings.AboutPrincipleReadOnlyTitle)], Localizer[nameof(LandingStrings.AboutPrincipleReadOnlyText)]),
        new(BitIconName.Savings, Localizer[nameof(LandingStrings.AboutPrincipleCostTitle)], Localizer[nameof(LandingStrings.AboutPrincipleCostText)]),
        new(BitIconName.Shield, Localizer[nameof(LandingStrings.AboutPrincipleSafeTitle)], Localizer[nameof(LandingStrings.AboutPrincipleSafeText)]),
        new(BitIconName.Switch, Localizer[nameof(LandingStrings.AboutPrincipleReplaceableTitle)], Localizer[nameof(LandingStrings.AboutPrincipleReplaceableText)])
    ];

    // The weave in the story band, in the picture's own units: warp threads stand across the whole width, and the weft is
    // woven through them, over one and under the next, row by row, the visitor's row in blue and still on its way.
    private const int ThreadWidth = 10;
    private const int ThreadGap = 8;
    private const int WarpCount = 24;
    private const int WeftCount = 6;
    private const int YourRow = 3;
    private const int YourRowWarps = 15;

    private const int WeaveWidth = WarpCount * (ThreadWidth + ThreadGap) - ThreadGap;
    private const int WeaveHeight = WeftCount * (ThreadWidth + ThreadGap) - ThreadGap;

    private static int At(int index) => index * (ThreadWidth + ThreadGap);

    private static readonly int[] WarpXs = [.. Enumerable.Range(0, WarpCount).Select(At)];

    /// <summary>The rows woven so far: each above the visitor's runs the whole width, the visitor's stops part way.</summary>
    private static readonly (int Y, int Length, bool IsYours)[] WeftRows =
        [.. Enumerable.Range(0, YourRow + 1).Select(row => (At(row), row == YourRow ? At(YourRowWarps) - ThreadGap / 2 : WeaveWidth, row == YourRow))];

    /// <summary>Where a warp thread lies over the weft: every other crossing, shifted by one on each row.</summary>
    private static readonly (int X, int Y)[] WarpOverWeft =
        [.. from row in Enumerable.Range(0, YourRow + 1)
            from warp in Enumerable.Range(0, row == YourRow ? YourRowWarps : WarpCount)
            where (warp + row) % 2 == 0
            select (At(warp), At(row))];

    /// <summary>
    /// The page as JSON-LD: the company in full, as the home page and /trust describe it (the same @id), the page as an
    /// AboutPage about it, and the way back to the home page. Only what the page shows.
    /// </summary>
    private string BuildJsonLd()
    {
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var canonicalUrl = LandingPageData.CanonicalOf(new Uri(NavigationManager.Uri));

        var page = AppHomeJsonLd.WebPage(canonicalUrl, siteUrl, Localizer[nameof(LandingStrings.AboutBitFabricPageTitle)],
            Localizer[nameof(LandingStrings.AboutBitFabricPageDescription)], AppHomeJsonLd.OrganizationId(siteUrl));
        page["@type"] = "AboutPage";

        return AppHomeJsonLd.Document(
            AppHomeJsonLd.Organization(siteUrl),
            page,
            AppHomeJsonLd.Breadcrumb(canonicalUrl, siteUrl, Localizer[nameof(LandingStrings.Home)], Localizer[nameof(LandingStrings.About)]));
    }
}
