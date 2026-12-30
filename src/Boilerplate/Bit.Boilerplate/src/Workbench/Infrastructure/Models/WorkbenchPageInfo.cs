using Microsoft.AspNetCore.Authorization;

namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>
/// A page of the catalog: its key, the resource keys of its texts, its component, the components it shows off,
/// and the design options and switches its views can pick.
/// </summary>
public sealed record WorkbenchPageInfo(string Key,
                                       string TitleKey,
                                       string DescriptionKey,
                                       string IconName,
                                       Type ComponentType,
                                       string CategoryKey,
                                       string[] Showcases,
                                       string? CaptionKey = null)
{
    public WorkbenchPageVariant[] Variants { get; init; } = [];

    public WorkbenchPageSwitch[] Switches { get; init; } = [];

    /// <summary>False for what the app shows in place of its shell, like its error card, and for a page that isn't a page of the app, like a landing page.</summary>
    public bool HasAppShell { get; init; } = true;

    /// <summary>False for a page that wears bit's own theme, as one without the app's shell does unless it says otherwise.</summary>
    public bool HasAppTheme { get => field || HasAppShell; init; }

    /// <summary>What the app's router would read from the address, such as a product's Id.</summary>
    public IReadOnlyDictionary<string, object?> RouteValues { get; init; } = new Dictionary<string, object?>();

    /// <summary>The scenario with the switches that stand for what an address of the app's page names, such as its section, for a link of the app that opens this page.</summary>
    public Func<WorkbenchScenario, Uri, WorkbenchScenario>? ReadAddress { get; init; }

    /// <summary>The app's page a host of the Workbench shows; the page itself when the catalog names it directly.</summary>
    public Type? AppPageType
    {
        get => IsAppPage ? ComponentType : field;
        init;
    }

    /// <summary>True for one of the app's own pages, which the catalog names directly and the view shows on the stand-ins of its server.</summary>
    public bool IsAppPage => ComponentType.Assembly == typeof(Boilerplate.Client.Core.Components.AppComponentBase).Assembly;

    /// <summary>A sign-in, sign-up or other identity page, or a host of one, which the app shows without its menu, as AppShell does.</summary>
    public bool IsIdentityPage => AppPageType is { } appPage && appPage.IsDefined(typeof(AuthorizeAttribute), inherit: true) is false && appPage.Namespace?.Contains("Client.Core.Components.Pages.Identity", StringComparison.Ordinal) is true;

    /// <summary>True when the page has an [Authorize] rule, so a signed-out visitor gets the not-authorized page instead.</summary>
    public bool NeedsSignIn => ComponentType.IsDefined(typeof(AuthorizeAttribute), inherit: true);

    /// <summary>The option each of the page's switches has in the scenario.</summary>
    public IEnumerable<WorkbenchPageSwitchOption> ResolveOptions(WorkbenchScenario scenario) => Switches.Select(pageSwitch => pageSwitch.Resolve(scenario));

    /// <summary>The design option the scenario names, or the first one.</summary>
    public WorkbenchPageVariant? ResolveVariant(WorkbenchScenario scenario) => Variants.FirstOrDefault(v => v.Key == scenario.Variant) ?? Variants.FirstOrDefault();
}
