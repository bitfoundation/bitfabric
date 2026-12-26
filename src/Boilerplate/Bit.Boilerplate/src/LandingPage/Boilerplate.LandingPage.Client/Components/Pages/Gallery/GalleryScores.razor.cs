namespace Boilerplate.LandingPage.Client.Components.Pages.Gallery;

public partial class GalleryScores
{
    private const string TestedAddress = "landingpage.bitfabric.co";
    private const string RunItYourself = "https://pagespeed.web.dev/report?url=landingpage.bitfabric.co&utm_source=search_console&form_factor=mobile&hl=en";

    private static readonly DateOnly testedOn = new(2026, 11, 4);

    [AutoInject] private IStringLocalizer<GalleryStrings> G = default!;

    [Parameter] public string? Class { get; set; }

    private string[] Labels() =>
    [
        G[nameof(GalleryStrings.GalleryScorePerformance)],
        G[nameof(GalleryStrings.GalleryScoreAccessibility)],
        G[nameof(GalleryStrings.GalleryScoreBestPractices)],
        G[nameof(GalleryStrings.GalleryScoreSeo)]
    ];

    private string TestedText() => G[nameof(GalleryStrings.GalleryScoreTested), testedOn.ToString("d MMMM yyyy", CurrentCulture)];
}
