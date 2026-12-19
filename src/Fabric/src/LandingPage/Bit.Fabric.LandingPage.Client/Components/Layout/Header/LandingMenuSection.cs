// [mirror] the top bar's sections - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Layout/Header/AppMenuSection.cs
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;

namespace Bit.Fabric.LandingPage.Client.Components.Layout.Header;

/// <summary>
/// A page in the top bar's menus (LandingTopBar): its name, the line the site already says about it, and every address that
/// marks it as the page shown.
/// </summary>
public sealed record LandingMenuLink(string Text, string Url, string? Line = null, string? IconName = null)
{
    /// <summary>Every address the page answers to, Url among them; none for a page of the app or of another site.</summary>
    public string[] Urls { get; init; } = [Url];

    /// <summary>A page of another site, such as the Workbench's demo, which opens in a tab of its own.</summary>
    public bool NewTab { get; init; }

    /// <summary>The letters a link with no icon shows instead, such as a product's or an AI agent's name.</summary>
    public string Monogram => string.Concat(Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(word => char.ToUpperInvariant(word[0])));
}

/// <summary>
/// A section of the top bar: a menu of pages, or one page (Pricing) when <see cref="IsPage"/>, with a line on what it gives
/// the visitor, which a phone's menu shows under its name, and a <see cref="Note"/> its menu opens with, where it has one.
/// </summary>
public sealed record LandingMenuSection(string Key, string Text, string IconName, string Gives, LandingMenuLink[] Links, bool IsPage = false, string? Note = null)
{
    /// <summary>A menu with more pages than one column holds lays them out in two.</summary>
    public bool IsWide => Links.Length > 4;
}

/// <summary>
/// The site's sections, in the order of the bar (bitfabric-internal/specs/app-shell.md, Horizon), the same as the app's:
/// the site's own pages under the current culture, and the visitor's projects in the app.
/// </summary>
public static class LandingMenuSections
{
    public const string ProductKey = "product";
    public const string PricingKey = "pricing";
    public const string WorkbenchKey = "workbench";
    public const string CompanyKey = "company";

    public static LandingMenuSection[] Create(IStringLocalizer<LandingStrings> localizer, LandingAddresses addresses)
    {
        static LandingMenuLink Link(string text, string? line, string? iconName, string url)
            => new(text, LandingCultures.GetCurrentCultureUrl(url), line, iconName)
            {
                Urls = [url, .. LandingCultures.Supported.Select(supported => LandingCultures.Localize(url, supported.Culture))]
            };

        LandingMenuLink InApp(string text, string? line, string? iconName, string url)
            => new(text, addresses.InApp(LandingCultures.GetCurrentCultureUrl(url)), line, iconName) { Urls = [] };

        static LandingMenuLink Demo(string text, string line, string iconName, string path)
            => new(text, $"{AppHomeNumbers.WorkbenchDemoUrl}/{path}", line, iconName) { Urls = [], NewTab = true };

        return
        [
            new(ProductKey, localizer[nameof(LandingStrings.AppMenuProduct)], BitIconName.Puzzle, localizer[nameof(LandingStrings.AppMenuProductGives)],
            [
                Link(localizer[nameof(LandingStrings.Features)], localizer[nameof(LandingStrings.FeaturesTitle)], BitIconName.Puzzle, LandingRoutes.Features),
                InApp(localizer[nameof(LandingStrings.MonitoringProjects)], localizer[nameof(LandingStrings.MonitoringPitchTitle)], BitIconName.Health, LandingRoutes.Projects),
                Link(localizer[nameof(LandingStrings.Cost)], localizer[nameof(LandingStrings.CostTitle)], BitIconName.Lightbulb, LandingRoutes.Cost)
            ]),

            new(PricingKey, localizer[nameof(LandingStrings.Pricing)], BitIconName.Savings, localizer[nameof(LandingStrings.AppMenuPricingGives)],
            [
                Link(localizer[nameof(LandingStrings.Pricing)], null, BitIconName.Savings, LandingRoutes.Pricing)
            ], IsPage: true),

            // The Workbench every project gets, in the template's demo
            new(WorkbenchKey, "Workbench", BitIconName.Devices2, localizer[nameof(LandingStrings.AppMenuWorkbenchGives)],
            [
                Demo(localizer[nameof(LandingStrings.AppMenuWorkbenchPages)], localizer[nameof(LandingStrings.AppMenuWorkbenchPagesLine)], BitIconName.Devices3, "pages"),
                Demo(localizer[nameof(LandingStrings.AppMenuWorkbenchProgress)], localizer[nameof(LandingStrings.AppMenuWorkbenchProgressLine)], BitIconName.TaskList, "progress"),
                Demo(localizer[nameof(LandingStrings.AppMenuWorkbenchBoards)], localizer[nameof(LandingStrings.AppMenuWorkbenchBoardsLine)], BitIconName.ViewDashboard, "boards")
            ], Note: localizer[nameof(LandingStrings.AppMenuWorkbenchNote)]),

            new(CompanyKey, localizer[nameof(LandingStrings.AppMenuCompany)], BitIconName.Info, localizer[nameof(LandingStrings.AppMenuCompanyGives)],
            [
                Link(localizer[nameof(LandingStrings.Trust)], localizer[nameof(LandingStrings.TrustPageTitle)], BitIconName.Shield, LandingRoutes.Trust),
                Link(localizer[nameof(LandingStrings.Terms)], localizer[nameof(LandingStrings.AppMenuTermsLine)], BitIconName.EntityExtraction, LandingRoutes.Terms),
                Link(localizer[nameof(LandingStrings.About)], localizer[nameof(LandingStrings.AboutTitle)], BitIconName.Info, LandingRoutes.About)
            ])
        ];
    }
}
