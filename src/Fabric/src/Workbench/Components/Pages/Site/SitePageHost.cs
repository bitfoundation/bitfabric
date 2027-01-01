using System.Text.RegularExpressions;

namespace Bit.Fabric.Workbench.Components.Pages.Site;

/// <summary>
/// Base of the hosts of bitfabric.co's own pages, every page of the landing page. A host renders the landing page's real
/// component, the way the monitoring pages' hosts do, so the Workbench shows what ships rather than a copy of it that drifts.
/// A link of one of these pages to another, such as Get started, opens that page here, in the view's settings.
/// </summary>
public abstract partial class SitePageHost : WorkbenchComponentBase
{
    public const string HomeKey = "app-home";

    public const string FeaturesKey = "app-features";

    public const string CostKey = "app-cost";

    public const string CliKey = "app-cli";

    public const string FeatureAuditKey = "app-feature-audit";

    public const string NewProjectKey = "new-project";

    public const string SetupProjectKey = "setup-project";

    public const string PricingKey = "app-pricing";

    public const string CompareKey = "app-compare";

    public const string ForKey = "app-for";

    public const string TrustKey = "app-trust";

    public const string AboutKey = "app-about";

    public const string TermsKey = "app-terms";

    public const string ReleasesKey = "app-releases";

    public const string OpenSourceLicensesKey = "app-open-source-licenses";

    public const string NotFoundKey = "app-not-found";

    public const string ContentsKey = "app-contents";

    /// <summary>Which of its addresses a page that serves several shows: the comparisons, the AI agents and the releases.</summary>
    public const string PageSwitch = "page";

    public const string HubPage = "hub";

    public const string EveryVersionPage = "every-version";

    public const string ReleasePage = "release";

    public const string PrereleasePage = "prerelease";

    /// <summary>The comparison pages, by the Page switch's value, their address and their name, in the hub's order.</summary>
    public static readonly (string Value, string Url, string TextKey)[] ComparePages =
    [
        (HubPage, PageUrls.Compare, nameof(WorkbenchStrings.SiteCompareHub)),
        ("lovable", PageUrls.CompareLovable, nameof(WorkbenchStrings.SiteCompareLovable)),
        ("bolt", PageUrls.CompareBolt, nameof(WorkbenchStrings.SiteCompareBolt)),
        ("base44", PageUrls.CompareBase44, nameof(WorkbenchStrings.SiteCompareBase44)),
        ("replit", PageUrls.CompareReplit, nameof(WorkbenchStrings.SiteCompareReplit)),
        ("v0", PageUrls.CompareV0, nameof(WorkbenchStrings.SiteCompareV0)),
        ("empty-project", PageUrls.CompareEmptyProject, nameof(WorkbenchStrings.SiteCompareEmptyProject)),
        ("starter-kits", PageUrls.CompareStarterKits, nameof(WorkbenchStrings.SiteCompareStarterKits))
    ];

    /// <summary>The AI agents' and models' pages, by the Page switch's value, their address and their name, in the hub's order.</summary>
    public static readonly (string Value, string Url, string TextKey)[] ForPages =
    [
        (HubPage, PageUrls.For, nameof(WorkbenchStrings.SiteForHub)),
        ("github-copilot", PageUrls.ForGitHubCopilot, nameof(WorkbenchStrings.SiteForCopilot)),
        ("codex", PageUrls.ForCodex, nameof(WorkbenchStrings.SiteForCodex)),
        ("claude-code", PageUrls.ForClaudeCode, nameof(WorkbenchStrings.SiteForClaudeCode)),
        ("gemini-cli", PageUrls.ForGeminiCli, nameof(WorkbenchStrings.SiteForGeminiCli)),
        ("antigravity", PageUrls.ForAntigravity, nameof(WorkbenchStrings.SiteForAntigravity)),
        ("cursor", PageUrls.ForCursor, nameof(WorkbenchStrings.SiteForCursor)),
        ("junie", PageUrls.ForJunie, nameof(WorkbenchStrings.SiteForJunie)),
        ("windsurf", PageUrls.ForWindsurf, nameof(WorkbenchStrings.SiteForWindsurf)),
        ("local-models", PageUrls.ForLocalModels, nameof(WorkbenchStrings.SiteForLocalModels)),
        ("chinese-models", PageUrls.ForChineseModels, nameof(WorkbenchStrings.SiteForChineseModels))
    ];

    /// <summary>The page here of each address of the landing page that one page serves alone.</summary>
    private static readonly Dictionary<string, string> pageKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        [PageUrls.Features] = FeaturesKey,
        [PageUrls.Cost] = CostKey,
        [PageUrls.Cli] = CliKey,
        [PageUrls.FeatureAudit] = FeatureAuditKey,
        [PageUrls.NewProject] = NewProjectKey,
        [PageUrls.SetupProject] = SetupProjectKey,
        [PageUrls.Pricing] = PricingKey,
        [PageUrls.Trust] = TrustKey,
        [PageUrls.About] = AboutKey,
        [PageUrls.Terms] = TermsKey,
        [PageUrls.PrivacyPolicy] = TermsKey,
        [PageUrls.OpenSourceLicenses] = OpenSourceLicensesKey,
        [PageUrls.NotFound] = NotFoundKey,
        [PageUrls.Contents] = ContentsKey
    };

    [AutoInject] private WorkbenchAppLinks appLinks = default!;

    [CascadingParameter(Name = BitAppShell.Container)] public ElementReference? AppShellContainer { get; set; }

    private IDisposable? linkHandler;

    private bool scrollToTop;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (IsPrerendering)
            return;

        linkHandler = appLinks.Add(TranslateAppLink);

        // A link to another address of the same page changes only the scenario, as this host stays where it is.
        ScenarioState.Changed += OnScenarioChanged;
    }

    private void OnScenarioChanged() => _ = InvokeAsync(StateHasChanged);

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (scrollToTop is false || AppShellContainer is not { } container)
            return;

        scrollToTop = false;
        await container.SetScrollTop(0);
    }

    /// <summary>The value of the Page switch of a page that serves several addresses.</summary>
    protected string PageOf(string pageKey) => WorkbenchPageCatalog.Find(pageKey)!.Switches.Single(s => s.Key == PageSwitch).Resolve(Scenario).Value;

    /// <summary>The address the Page switch picks.</summary>
    protected string UrlOf(string pageKey, (string Value, string Url, string TextKey)[] pages) => pages.First(page => page.Value == PageOf(pageKey)).Url;

    /// <summary>Follows a link of the landing page to the page here that shows its address; null leaves it to others.</summary>
    private Func<Task>? TranslateAppLink(Uri target) => FindPage(target) is { } found ? Go(found.PageKey, found.Page) : null;

    /// <summary>The page here that shows an address of the landing page, and the value of its Page switch, if it has one.</summary>
    public static (string PageKey, string? Page)? FindPage(Uri target)
    {
        var path = CultureSegmentRegex().Replace(target.AbsolutePath, string.Empty).TrimEnd('/');

        if (path.Length is 0)
            return (HomeKey, null);

        if (ComparePages.FirstOrDefault(page => Is(path, page.Url)) is { Value: { } compare })
            return (CompareKey, compare);

        if (ForPages.FirstOrDefault(page => Is(path, page.Url)) is { Value: { } agent })
            return (ForKey, agent);

        if (Is(path, PageUrls.Releases))
            return (ReleasesKey, EveryVersionPage);

        // An address of no sample version opens the not-found page, as the site does for a version it doesn't have.
        if (path.StartsWith($"{PageUrls.Releases}/", StringComparison.OrdinalIgnoreCase))
        {
            var version = path[(PageUrls.Releases.Length + 1)..];

            return version == WorkbenchReleaseNotesController.Prerelease.Version ? (ReleasesKey, PrereleasePage)
                : WorkbenchReleaseNotesController.Versions.Any(sample => sample.Version == version) ? (ReleasesKey, ReleasePage)
                : (NotFoundKey, null);
        }

        return pageKeys.TryGetValue(path, out var pageKey) ? (pageKey, null) : null;
    }

    private static bool Is(string path, string url) => string.Equals(path, url, StringComparison.OrdinalIgnoreCase);

    /// <summary>Opens a page in this view, on the given value of its Page switch, if it has one.</summary>
    private Func<Task> Go(string pageKey, string? page = null) => async () =>
    {
        var scenario = (Scenario with { Variant = null, Switches = null }).WithSwitch(PageSwitch, page);
        var isSamePage = string.Equals(new Uri(NavigationManager.Uri).Segments[^1].Trim('/'), pageKey, StringComparison.OrdinalIgnoreCase);

        // The site opens another address at its top, while the app shell keeps its place when only the query changes.
        scrollToTop = isSamePage && scenario.Switches != Scenario.Switches;

        // The page that opens reads its switches from the scenario, which a navigation in the same circuit doesn't parse again.
        ScenarioState.Set(scenario);
        NavigationManager.NavigateTo(WorkbenchUrls.Preview(pageKey, scenario, PaneId), replace: true);

        // Another page tells the shell itself (See PreviewPage); on the same page, the shell hears of the new switches from here.
        if (isSamePage)
        {
            await ReportScenario(scenario);
        }
    };

    public override async ValueTask DisposeAsync()
    {
        linkHandler?.Dispose();
        ScenarioState.Changed -= OnScenarioChanged;

        await base.DisposeAsync();
    }

    /// <summary>The culture segment the app's routes may start with, such as /fa-IR/new or /fa-IR.</summary>
    [GeneratedRegex("^/[a-z]{2}-[A-Z]{2}(?=/|$)")]
    private static partial Regex CultureSegmentRegex();
}
