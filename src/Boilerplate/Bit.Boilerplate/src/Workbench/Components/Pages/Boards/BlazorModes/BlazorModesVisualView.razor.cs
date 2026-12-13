//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorModes;

/// <summary>A visual among the Blazor modes, pre-rendering and PWA guide's text (<see cref="BlazorModesVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class BlazorModesVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class BlazorModesVisuals
{
    /// <summary>The three host pages, what each runs and the Blazor script it loads.</summary>
    public const string Hosts = "hosts";

    /// <summary>A first load with pre-rendering off beside one with it on: what the reader and a crawler see at each step.</summary>
    public const string FirstLoad = "first-load";

    /// <summary>The service worker's four modes side by side, on the same rows.</summary>
    public const string WorkerModes = "worker-modes";
    //#if (offlineDb != true)

    /// <summary>Three devices' first visits under Blazor Auto: on the server or in the browser, and what each visit measured.</summary>
    public const string AutoVisits = "auto-visits";
    //#endif
}
