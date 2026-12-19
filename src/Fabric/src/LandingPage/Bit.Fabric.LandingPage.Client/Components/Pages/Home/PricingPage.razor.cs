namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// bitfabric.co/pricing: the plans, what the money pays for, examples of who
/// pays what, why a serious product costs less here, what stays true whatever the
/// visitor pays, what they pay others and the questions they ask, then the way to start. Its words are
/// <see cref="AppPricing"/>'s, which /pricing.txt writes out too.
/// </summary>
public partial class PricingPage
{
    private static string GetStartedUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject);

    /// <summary>Why a real app costs less, in the page's language.</summary>
    private static string CostUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Cost);

    private string MarkdownUrl => $"{AppHomeJsonLd.SiteUrlOf(NavigationManager)}{AppPricing.MarkdownUrl}";

    /// <summary>
    /// The page as JSON-LD: a WebPage about bit Fabric (the home page's SoftwareApplication, by its @id) and the way back to
    /// the home page. No offer: a price of 0 would read as the whole thing being free, when the AI plan, the server and the domain
    /// cost money.
    /// </summary>
    private string BuildJsonLd()
    {
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var title = Localizer[nameof(LandingStrings.PricingPageTitle)].Value;

        return AppHomeJsonLd.Document(
            AppHomeJsonLd.WebPage(CanonicalUrl, siteUrl, title, Localizer[nameof(LandingStrings.PricingPageDescription)], AppHomeJsonLd.SoftwareId(siteUrl)),
            AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, Localizer[nameof(LandingStrings.Home)], Localizer[nameof(LandingStrings.Pricing)]));
    }
}
