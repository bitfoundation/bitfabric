using Microsoft.AspNetCore.Authorization;

namespace Bit.Fabric.Workbench.Infrastructure.Models;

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

    /// <summary>False for a page that isn't a page of the app, like a landing page: the app's shell is never drawn around it.</summary>
    public bool HasAppShell { get; init; } = true;

    /// <summary>False for a page never seen on a phone, like a view of VS Code: no phone's status bar is drawn over it.</summary>
    public bool HasDeviceStatusBar { get; init; } = true;

    /// <summary>
    /// The views a bare /pages/{key} opens with, as a query string, for a page with a size of its own, like a view of VS
    /// Code: device=custom&amp;size=300x900&amp;frame=false. Null keeps the views the Workbench shows.
    /// </summary>
    public string? DefaultViews { get; init; }

    /// <summary>True when the page has an [Authorize] rule, so a signed-out visitor gets the not-authorized page instead.</summary>
    public bool NeedsSignIn => ComponentType.IsDefined(typeof(AuthorizeAttribute), inherit: true);

    /// <summary>The design option the scenario names, or the first one.</summary>
    public WorkbenchPageVariant? ResolveVariant(WorkbenchScenario scenario) => Variants.FirstOrDefault(v => v.Key == scenario.Variant) ?? Variants.FirstOrDefault();
}
