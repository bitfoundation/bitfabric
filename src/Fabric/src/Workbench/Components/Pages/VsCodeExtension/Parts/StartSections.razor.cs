using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>The sidebar's cards for getting started: the update notice, the AI tools, the prompts and, where the layout puts it, the stars.</summary>
public partial class StartSections
{
    [Parameter, EditorRequired] public ExtensionProject Project { get; set; } = default!;

    [Parameter] public ExtensionRelease? Release { get; set; }

    [Parameter, EditorRequired] public IReadOnlySet<string> Hidden { get; set; } = default!;

    /// <summary>Whether the star card shows here; the one-column layout puts it further down, above the settings.</summary>
    [Parameter] public bool ShowStar { get; set; }

    [Parameter] public bool WasStarred { get; set; }

    [Parameter] public bool HasGitHub { get; set; }

    /// <summary>How many prompts show, beside the pane's title; nothing when the user hid them all.</summary>
    private int? PromptCount => Project.Prompts.Count(prompt => Hidden.Contains(ExtensionSamples.PromptCard(prompt.Key)) is false) is > 0 and var count ? count : null;
}
