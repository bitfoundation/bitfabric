namespace Bit.Fabric.Client.Core.Components.Layout.Header;

/// <summary>
/// A page in the top bar's menus (AppTopBar): its name, the line the app already says about it, and every address that
/// marks it as the page shown.
/// </summary>
public sealed record AppMenuLink(string Text, string Url, string? Line = null, string? IconName = null)
{
    /// <summary>Every address the page answers to, Url among them (See MainLayout.AddCultureUrls).</summary>
    public string[] Urls { get; init; } = [Url];

    /// <summary>The letters a link with no icon shows instead, such as a product's or an AI agent's name.</summary>
    public string Monogram => string.Concat(Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(word => char.ToUpperInvariant(word[0])));
}

/// <summary>
/// A section of the top bar: a menu of pages, or one page (Pricing) when <see cref="IsPage"/>, with a line on what it gives
/// the visitor, which a phone's menu shows under its name.
/// </summary>
public sealed record AppMenuSection(string Key, string Text, string IconName, string Gives, AppMenuLink[] Links, bool IsPage = false)
{
    /// <summary>A menu with more pages than one column holds lays them out in two.</summary>
    public bool IsWide => Links.Length > 4;
}

/// <summary>
/// The site's sections, in the order of the bar (bitfabric-internal/specs/app-shell.md, Horizon). The app and the Workbench
/// build them alike: each turns a page's address (a <see cref="PageUrls"/> constant) into the link it opens and the
/// addresses that mark it, the app under the current culture, the Workbench to its own designs.
/// </summary>
public static class AppMenuSections
{
    public const string ProductKey = "product";
    public const string PricingKey = "pricing";
    public const string CompareKey = "compare";
    public const string AgentsKey = "agents";
    public const string CompanyKey = "company";

    public static AppMenuSection[] Create(IStringLocalizer<AppStrings> localizer, Func<string, string> href, Func<string[], string[]> addresses)
    {
        AppMenuLink Link(string text, string? line, string? iconName, params string[] urls)
            => new(text, href(urls[0]), line, iconName) { Urls = addresses(urls) };

        return
        [
            new(ProductKey, localizer[nameof(AppStrings.AppMenuProduct)], BitIconName.Puzzle, localizer[nameof(AppStrings.AppMenuProductGives)],
            [
                Link(localizer[nameof(AppStrings.Features)], localizer[nameof(AppStrings.FeaturesTitle)], BitIconName.Puzzle, PageUrls.Features),
                Link(localizer[nameof(AppStrings.MonitoringProjects)], localizer[nameof(AppStrings.MonitoringPitchTitle)], BitIconName.Health, PageUrls.Projects, PageUrls.AddProject, PageUrls.Licenses),
                Link(localizer[nameof(AppStrings.Cost)], localizer[nameof(AppStrings.CostTitle)], BitIconName.Lightbulb, PageUrls.Cost)
            ]),

            new(PricingKey, localizer[nameof(AppStrings.Pricing)], BitIconName.Savings, localizer[nameof(AppStrings.AppMenuPricingGives)],
            [
                Link(localizer[nameof(AppStrings.Pricing)], null, BitIconName.Savings, PageUrls.Pricing)
            ], IsPage: true),

            new(CompareKey, localizer[nameof(AppStrings.Compare)], BitIconName.Table, localizer[nameof(AppStrings.AppMenuCompareGives)],
            [
                Link(localizer[nameof(AppStrings.CompareAllComparisons)], localizer[nameof(AppStrings.CompareHubTitle)], BitIconName.Table, PageUrls.Compare),
                Link("Lovable", localizer[nameof(AppStrings.CompareLovableCard)], null, PageUrls.CompareLovable),
                Link("Bolt", localizer[nameof(AppStrings.CompareBoltCard)], null, PageUrls.CompareBolt),
                Link("Base44", localizer[nameof(AppStrings.CompareBase44Card)], null, PageUrls.CompareBase44),
                Link("Replit", localizer[nameof(AppStrings.CompareReplitCard)], null, PageUrls.CompareReplit),
                Link("v0", localizer[nameof(AppStrings.CompareV0Card)], null, PageUrls.CompareV0),
                Link(localizer[nameof(AppStrings.AppMenuEmptyProject)], localizer[nameof(AppStrings.CompareEmptyCard)], BitIconName.Page, PageUrls.CompareEmptyProject),
                Link(localizer[nameof(AppStrings.AppMenuStarterKits)], localizer[nameof(AppStrings.CompareKitsCard)], BitIconName.Package, PageUrls.CompareStarterKits)
            ]),

            new(AgentsKey, localizer[nameof(AppStrings.ForHubName)], BitIconName.Robot, localizer[nameof(AppStrings.AppMenuAgentsGives)],
            [
                Link(localizer[nameof(AppStrings.ForAllAgents)], localizer[nameof(AppStrings.ForHubTitle)], BitIconName.Robot, PageUrls.For),
                Link("GitHub Copilot", localizer[nameof(AppStrings.ForCopilotCard)], null, PageUrls.ForGitHubCopilot),
                Link("Claude Code", localizer[nameof(AppStrings.ForClaudeCard)], null, PageUrls.ForClaudeCode),
                Link("Codex", localizer[nameof(AppStrings.ForCodexCard)], null, PageUrls.ForCodex),
                Link("Cursor", localizer[nameof(AppStrings.ForCursorCard)], null, PageUrls.ForCursor),
                Link("Antigravity", localizer[nameof(AppStrings.ForAntigravityCard)], null, PageUrls.ForAntigravity),
                Link("Gemini CLI", localizer[nameof(AppStrings.ForGeminiCard)], null, PageUrls.ForGeminiCli),
                Link("Junie", localizer[nameof(AppStrings.ForJunieCard)], null, PageUrls.ForJunie),
                Link("Devin Desktop", localizer[nameof(AppStrings.ForDevinCard)], null, PageUrls.ForWindsurf),
                Link(localizer[nameof(AppStrings.ForLocalName)], localizer[nameof(AppStrings.ForLocalCard)], BitIconName.TVMonitor, PageUrls.ForLocalModels),
                Link(localizer[nameof(AppStrings.ForChineseName)], localizer[nameof(AppStrings.ForChineseCard)], BitIconName.Globe, PageUrls.ForChineseModels)
            ]),

            new(CompanyKey, localizer[nameof(AppStrings.AppMenuCompany)], BitIconName.Info, localizer[nameof(AppStrings.AppMenuCompanyGives)],
            [
                Link(localizer[nameof(AppStrings.Trust)], localizer[nameof(AppStrings.TrustPageTitle)], BitIconName.Shield, PageUrls.Trust),
                Link(localizer[nameof(AppStrings.Terms)], localizer[nameof(AppStrings.AppMenuTermsLine)], BitIconName.EntityExtraction, PageUrls.Terms, PageUrls.PrivacyPolicy),
                Link(localizer[nameof(AppStrings.About)], localizer[nameof(AppStrings.AboutTitle)], BitIconName.Info, PageUrls.About, PageUrls.OpenSourceLicenses)
            ])
        ];
    }
}
