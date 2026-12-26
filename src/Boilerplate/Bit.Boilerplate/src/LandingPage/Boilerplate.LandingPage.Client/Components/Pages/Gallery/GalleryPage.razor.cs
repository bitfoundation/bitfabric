using Boilerplate.LandingPage.Client.Components.Tour;

namespace Boilerplate.LandingPage.Client.Components.Pages.Gallery;

public partial class GalleryPage
{
    private const string All = "all";
    private const string Launched = "launched";
    private const string PreLaunch = "pre-launch";

    [AutoInject] private LandingTourLauncher tourLauncher = default!;
    [AutoInject] private IStringLocalizer<GalleryStrings> G = default!;
    [AutoInject] private IStringLocalizer<TourStrings> T = default!;
    [AutoInject] private IStringLocalizerFactory localizerFactory = default!;

    private string? filter = All;
    private BitChoiceGroupItem<string>[] filters = [];
    private string[] chatSuggestions = [];

    protected override void OnParametersSet()
    {
        filters =
        [
            new() { Value = All, Text = G[nameof(GalleryStrings.GalleryFilterAll)] },
            new() { Value = Launched, Text = G[nameof(GalleryStrings.GalleryFilterLaunched)] },
            new() { Value = PreLaunch, Text = G[nameof(GalleryStrings.GalleryFilterPreLaunch)] }
        ];

        chatSuggestions =
        [
            G[nameof(GalleryStrings.ChatGallerySuggestion1)],
            G[nameof(GalleryStrings.ChatGallerySuggestion2)],
            G[nameof(GalleryStrings.ChatGallerySuggestion3)]
        ];

        base.OnParametersSet();
    }

    private IEnumerable<LandingSite> Shown() => filter switch
    {
        Launched => LandingSites.All.Where(s => s.IsPreLaunch is false),
        PreLaunch => LandingSites.All.Where(s => s.IsPreLaunch),
        _ => LandingSites.All
    };

    private GallerySample[] Samples() => [.. Shown().Select(site => new GallerySample(site, localizerFactory.Create(site.Strings), G[site.Mode switch
    {
        LandingLaunchMode.Launched => nameof(GalleryStrings.GalleryModeLaunched),
        LandingLaunchMode.Staged => nameof(GalleryStrings.GalleryModeStaged),
        _ => nameof(GalleryStrings.GalleryModePreLaunch)
    }], LocalUrl(site.Path)))];
}
