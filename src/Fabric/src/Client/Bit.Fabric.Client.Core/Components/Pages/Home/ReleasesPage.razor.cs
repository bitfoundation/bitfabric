using Bit.Fabric.Client.Core.Components.Pages.Home.Parts;
using Bit.Fabric.Shared.Features.ReleaseNotes;
using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Home;

/// <summary>
/// bitfabric.co/releases and a page per version, such as /releases/11.0.0 (bitfabric-internal/specs/home-page.md, "The release
/// notes"): what each version brings a visitor, in plain words, from the release notes api, rendered on the server so search
/// engines and AI agents read it. A version without notes ends at the not-found page: Server.Web sends a crawler there before
/// the page renders, and the page sends a visitor who reached it in the app.
/// </summary>
public partial class ReleasesPage
{
    /// <summary>The version in the address; none on /releases, which lists them.</summary>
    [Parameter] public string? Version { get; set; }

    [AutoInject] private IReleaseNotesController releaseNotesController = default!;

    private ReleaseVersionDto[] versions = [];

    private ReleaseNotesDto? notes;

    private static string GetStartedUrl => CultureInfoManager.GetCurrentCultureUrl(PageUrls.NewProject);

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        notes = null;
        versions = await releaseNotesController.GetVersions(CurrentCancellationToken);

        if (Version is null)
            return;

        try
        {
            notes = await releaseNotesController.GetNotes(Version, CultureInfo.CurrentUICulture.Name, CurrentCancellationToken);
        }
        catch (ResourceNotFoundException) when (InPrerenderSession is false)
        {
            NavigationManager.NavigateTo($"{PageUrls.NotFound}?url={Uri.EscapeDataString(NavigationManager.GetRelativePath())}", replace: true);
        }
    }

    private string Title => notes is null
        ? Localizer[nameof(AppStrings.ReleasesPageTitle)]
        : Localizer[nameof(AppStrings.ReleasesVersionTitle), notes.Version];

    private string Description => notes is null
        ? Localizer[nameof(AppStrings.ReleasesPageDescription)]
        : Localizer[nameof(AppStrings.ReleasesVersionDescription), notes.Version, DayOf(notes)];

    private static AppHomeTile[] TilesOf(ReleaseHighlightGroupDto group)
        => [.. group.Highlights.Select(highlight => new AppHomeTile(highlight.Icon, highlight.Title, highlight.Text))];

    private static string UrlOf(ReleaseVersionDto version) => CultureInfoManager.GetCurrentCultureUrl(PageUrls.Release(version.Version));

    private static string DayOf(ReleaseVersionDto version) => version.ReleasedOn.ToString("d MMMM yyyy", CultureInfo.CurrentUICulture);

    /// <summary>The page as JSON-LD: a WebPage about bit Fabric, dated for a version, and the way back to the home page.</summary>
    private string BuildJsonLd()
    {
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var home = Localizer[nameof(AppStrings.Home)].Value;
        var listTitle = Localizer[nameof(AppStrings.ReleasesPageTitle)].Value;

        var webPage = AppHomeJsonLd.WebPage(CanonicalUrl, siteUrl, Title, Description, AppHomeJsonLd.SoftwareId(siteUrl));

        if (notes is null)
        {
            return AppHomeJsonLd.Document(webPage, AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, home, listTitle));
        }

        webPage["datePublished"] = notes.ReleasedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return AppHomeJsonLd.Document(webPage, AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, home, notes.Version, listTitle, PageUrls.Releases));
    }
}
