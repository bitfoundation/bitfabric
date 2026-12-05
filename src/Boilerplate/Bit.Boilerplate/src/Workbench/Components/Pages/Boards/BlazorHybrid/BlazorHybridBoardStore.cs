namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorHybrid;

/// <summary>
/// The Version the reader picked on the .NET MAUI and Blazor Hybrid board's store version visual, an index into
/// BlazorHybridFacts.VersionSamples. It is saved, so a reload shows the one that was left.
/// </summary>
[BlexStore(Name = "blazor-hybrid-board", Persist = true)]
public partial class BlazorHybridBoardStore
{
    [BlexState] private int _version = 2;

    [BlexAction] private void OnSetVersion(int version) => Version = version;
}
