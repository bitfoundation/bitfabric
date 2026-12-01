namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>A pane of the sidebar, open unless the user folded it; the store keeps which ones they folded.</summary>
public partial class ExtensionPane
{
    [Parameter, EditorRequired] public string Key { get; set; } = default!;

    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    /// <summary>How many items the pane holds, shown beside its title; nothing when null.</summary>
    [Parameter] public int? Count { get; set; }

    [Parameter] public string? CountLabel { get; set; }

    [Parameter] public RenderFragment? HeaderActions { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool IsOpen => Store.ClosedPanes.Contains(Key) is false;
}
