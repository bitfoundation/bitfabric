namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>What the home page, <c>/features</c> and <c>/contents</c> show: the numbers that earn trust, and where they and the live demo are.</summary>
public static class AppHomeNumbers
{
    /// <summary>
    /// bit platform's repository, whose stars the numbers count: the stars link to it, on the page and in its text copy, so a
    /// reader, or the AI it asks, that looks for them finds them there rather than in bit Fabric's own repository.
    /// </summary>
    public const string GitHubUrl = "https://github.com/bitfoundation/bitplatform";

    /// <summary>
    /// Where the improvements a month are counted: bit platform's monthly Pulse on GitHub, its merged pull requests, closed issues
    /// and commits of the last month. The figure links to it wherever a visitor can click it, and the pages' text copies keep its address.
    /// </summary>
    public const string ImprovementsUrl = "https://github.com/bitfoundation/bitplatform/pulse?period=monthly";

    /// <summary>The bit platform team's admin panel demo on the web, built on the same template.</summary>
    public const string AdminPanelDemoUrl = "https://adminpanel.bitfabric.co/dashboard";

    /// <summary>The template's Workbench on sample data, with its pages, boards and a Progress task, open to anyone.</summary>
    public const string WorkbenchDemoUrl = "https://workbench.bitfabric.co";

    /// <summary>The Admin demo's status page on bit platform's own domain, with bit platform's logo and color (See Tenant.LogoId).</summary>
    public const string OwnDomainStatusPageUrl = "https://status.bitplatform.dev";

    /// <summary>The Sales demo's two sample stores, one app in two brands, each at an address of its own.</summary>
    public static readonly AppHomeStore[] WhiteLabelStores =
    [
        new("willow", "Willow Home", "https://willow.bitfabric.co", "#0f6cbd", "Ava"),
        new("summit", "Summit Outdoor", "https://summit.bitfabric.co", "#c2541d", "Scout")
    ];

    /// <summary>The Admin demo's public status page, on Production's app, in the visitor's language: the demos are watched by Production only.</summary>
    public static string DemoStatusPageUrl => $"https://app.bitfabric.co/{CultureInfo.CurrentUICulture.Name}/status/bit-adminpanel";

    // Written in the page and updated by hand, here only: the texts that name them take them as arguments: 1,382 stars and
    // 127 contributors on 2026-11-07. The 500+ improvements a month, checked with GitHub's API on 2026-12-01 for the 30 days
    // since 2026-11-01: 508 merged pull requests, 554 closed issues and 503 commits on develop, as ImprovementsUrl shows them.
    // The downloads are of bit platform's packages on nuget.org, named "downloads" alone, as the persona has never heard of NuGet.
    public const string GitHubStars = "1.4K";
    public const string Contributors = "120+";
    public const string Downloads = "10M+";
    public const string ImprovementsAMonth = "500+";

    /// <summary>
    /// The numbers with their labels, and where the ones that can be checked are checked: the stars on bit platform's repository,
    /// the improvements a month on its monthly Pulse.
    /// </summary>
    public static (string Number, string Label, string? Url)[] Of(IStringLocalizer<LandingStrings> localizer) =>
    [
        (GitHubStars, localizer[nameof(LandingStrings.AppHomeGitHubStars)], GitHubUrl),
        (Contributors, localizer[nameof(LandingStrings.AppHomeContributors)], null),
        (Downloads, localizer[nameof(LandingStrings.AppHomeDownloads)], null),
        (ImprovementsAMonth, localizer[nameof(LandingStrings.AppHomeImprovementsAMonth)], ImprovementsUrl)
    ];
}
