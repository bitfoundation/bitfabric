using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// bitfabric.co/releases and a page per version, such as /releases/11.0.0 (bitfabric-internal/specs/home-page.md, "The release
/// notes"): what each version brings a visitor, in plain words, from the release notes api, rendered on the server so search
/// engines and AI agents read it. A version without notes ends at the not-found page: the landing server sends a crawler there before
/// the page renders, and the page sends a visitor who reached it in the app.
/// </summary>
public partial class ReleasesPage
{
    /// <summary>The version in the address; none on /releases, which lists them.</summary>
    [Parameter] public string? Version { get; set; }

    [AutoInject] private IReleaseNotesClient releaseNotes = default!;

    /// <summary>Every version, the prerendered page's kept for the browser's.</summary>
    [PersistentState] public ReleaseVersionDto[]? Versions { get; set; }

    /// <summary>The version's notes, the prerendered page's kept for the browser's.</summary>
    [PersistentState] public ReleaseNotesDto? Notes { get; set; }

    private static string GetStartedUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject);

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        Versions ??= await releaseNotes.GetVersions(CurrentCancellationToken);

        if (Version is null)
        {
            Notes = null;
            return;
        }

        if (string.Equals(Notes?.Version, Version, StringComparison.OrdinalIgnoreCase))
            return;

        Notes = await releaseNotes.GetNotes(Version, CultureInfo.CurrentUICulture.Name, CurrentCancellationToken);

        if (Notes is not null)
            return;

        if (InPrerenderSession)
        {
            // LandingReleases has the version and the api doesn't know it yet
            PageCompleteness.MarkIncomplete();
        }
        else
        {
            NavigationManager.NavigateTo($"{LandingRoutes.NotFound}?url={Uri.EscapeDataString(NavigationManager.ToBaseRelativePath(NavigationManager.Uri))}", replace: true);
        }
    }

    private string Title => Notes is null
        ? Localizer[nameof(LandingStrings.ReleasesPageTitle)]
        : Localizer[nameof(LandingStrings.ReleasesVersionTitle), Notes.Version];

    private string Description => Notes is null
        ? Localizer[nameof(LandingStrings.ReleasesPageDescription)]
        : Localizer[nameof(LandingStrings.ReleasesVersionDescription), Notes.Version, DayOf(Notes)];

    private static AppHomeTile[] TilesOf(ReleaseHighlightGroupDto group)
        => [.. group.Highlights.Select(highlight => new AppHomeTile(highlight.Icon, highlight.Title, highlight.Text))];

    private static string UrlOf(ReleaseVersionDto version) => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Release(version.Version));

    private static string DayOf(ReleaseVersionDto version) => version.ReleasedOn.ToString("d MMMM yyyy", CultureInfo.CurrentUICulture);

    /// <summary>The page as JSON-LD: a WebPage about bit Fabric, dated for a version, and the way back to the home page.</summary>
    private string BuildJsonLd()
    {
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var home = Localizer[nameof(LandingStrings.Home)].Value;
        var listTitle = Localizer[nameof(LandingStrings.ReleasesPageTitle)].Value;

        var webPage = AppHomeJsonLd.WebPage(CanonicalUrl, siteUrl, Title, Description, AppHomeJsonLd.SoftwareId(siteUrl));

        if (Notes is null)
        {
            return AppHomeJsonLd.Document(webPage, AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, home, listTitle));
        }

        webPage["datePublished"] = Notes.ReleasedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return AppHomeJsonLd.Document(webPage, AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, home, Notes.Version, listTitle, LandingRoutes.Releases));
    }
}
