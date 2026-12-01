namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>A section of the bit tab in the editor area, the wide counterpart of a sidebar pane.</summary>
public partial class HomeSection
{
    [Parameter, EditorRequired] public string Key { get; set; } = default!;

    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter, EditorRequired] public string IconName { get; set; } = default!;

    /// <summary>How many items the section holds, beside its title; nothing when null.</summary>
    [Parameter] public int? Count { get; set; }

    /// <summary>In the main column: on the page itself, as what it holds are cards of their own.</summary>
    [Parameter] public bool Plain { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string HeadingId => $"home-{Key}";
}
