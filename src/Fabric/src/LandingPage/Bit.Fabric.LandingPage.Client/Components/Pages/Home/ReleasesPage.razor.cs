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

    /// <summary>Whether what this address shows couldn't be fetched, so the page says so and offers to try again.</summary>
    private bool isFailed;

    private static string GetStartedUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject);

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        await Load();
    }

    private async Task Load()
    {
        var version = Version;
        isFailed = false;

        try
        {
            if (version is null)
            {
                Notes = null;
            }
            else if (string.Equals(Notes?.Version, version, StringComparison.OrdinalIgnoreCase) is false)
            {
                var notes = await releaseNotes.GetNotes(version, CultureInfo.CurrentUICulture.Name, CurrentCancellationToken);

                // The visitor has moved on meanwhile, to what another call brings
                if (version != Version)
                    return;

                Notes = notes;

                if (notes is null)
                {
                    LeaveUnknownVersion();
                    return;
                }
            }

            Versions ??= await releaseNotes.GetVersions(CurrentCancellationToken);
        }
        catch when (version == Version)
        {
            isFailed = true;

            // Not another version's under this one's address
            if (string.Equals(Notes?.Version, version, StringComparison.OrdinalIgnoreCase) is false)
            {
                Notes = null;
            }

            throw;
        }
    }

    private void LeaveUnknownVersion()
    {
        if (InPrerenderSession)
        {
            // LandingReleases has the version and the api doesn't know it yet
            PageCompleteness.MarkIncomplete();
        }
        else
        {
            NavigationManager.NavigateTo($"{LandingCultures.GetCurrentCultureUrl(LandingRoutes.NotFound)}?url={Uri.EscapeDataString(NavigationManager.ToBaseRelativePath(NavigationManager.Uri))}", replace: true);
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
