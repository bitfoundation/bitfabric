namespace Bit.Fabric.LandingPage.Client.Components.Common;

public partial class LandingPageData
{
    /// <summary>
    /// bit Fabric's card, 1200 by 630 as Open Graph asks: its mark, its tagline and the five platforms. Its version changes
    /// with the picture, as networks keep a preview by its address.
    /// </summary>
    private const string DefaultCard = "images/og/bit-fabric.png?v=1";

    /// <summary>Where the page's <see cref="Title"/> shows, under the top bar.</summary>
    public const string TitleSectionName = "landing-page-title";

    [Parameter] public string? PageTitle { get; set; }

    [Parameter] public string? Title { get; set; }

    /// <summary>This page's own meta description. Left unset, the site-wide one is used.</summary>
    [Parameter] public string? Description { get; set; }

    /// <summary>A page's own card instead of bit Fabric's: the same size, from <c>images/og</c>, with its version in the address too.</summary>
    [Parameter] public string? ShareCard { get; set; }

    /// <summary>What the page's own card shows, for those who can't see it.</summary>
    [Parameter] public string? ShareCardAlt { get; set; }

    /// <summary>Whatever else this page wants in the document head, such as a schema.</summary>
    [Parameter] public RenderFragment? Head { get; set; }

    /// <summary>
    /// <paramref name="uri"/> without its query and trailing slash: without it, <c>?utm_source=x</c> is a page of its own to
    /// a search engine. A language's home page, <c>/en-US/</c>, keeps its slash.
    /// </summary>
    public static string CanonicalOf(Uri uri)
    {
        var path = uri.AbsolutePath.TrimEnd('/');

        if (path.Length is 0)
        {
            path = "/";
        }
        else if (path.LastIndexOf('/') is 0 && LandingCultures.InvariantGlobalization is false && LandingCultures.Find(path[1..]) is not null)
        {
            path = $"{path}/";
        }

        return $"{uri.GetLeftPart(UriPartial.Authority)}{path}";
    }

    private string Url => CanonicalOf(new Uri(NavigationManager.Uri));

    private string ShareTitle => PageTitle ?? Title ?? "bit Fabric";

    private string MetaDescription => Description ?? Localizer[nameof(LandingStrings.DescriptionMetaTagValue)];

    private bool NoIndex => LandingRoutes.IsNoIndex(new Uri(NavigationManager.Uri));

    private string Image => new Uri(new Uri(NavigationManager.BaseUri), ShareCard ?? DefaultCard).ToString();

    private string ImageAlt => ShareCard is null ? Localizer[nameof(LandingStrings.AppSharePreviewImageAlt)] : ShareCardAlt ?? ShareTitle;

    /// <summary>Open Graph writes a locale with an underscore: fa_IR, en_US.</summary>
    private static string OpenGraphLocale(CultureInfo culture) => culture.Name.Replace('-', '_');
}
