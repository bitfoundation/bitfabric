using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The prompts a user can give their AI for the template's skills, the ones bit CLI shows while it works too, each on a
/// card of its own with a Copy button and an X that hides it for good in this project.
/// </summary>
public partial class PromptCards
{
    [Parameter, EditorRequired] public ExtensionPrompt[] Prompts { get; set; } = [];

    /// <summary>The cards hidden in this view, the switch's and the user's.</summary>
    [Parameter, EditorRequired] public IReadOnlySet<string> Hidden { get; set; } = default!;

    private IEnumerable<(string Group, string Label)> Groups =>
    [
        ("", T("All", "همه")),
        (nameof(PromptGroup.Build), T("Build", "ساختن")),
        (nameof(PromptGroup.Look), T("Look", "ظاهر")),
        (nameof(PromptGroup.Ship), T("Ship", "انتشار")),
        (nameof(PromptGroup.Fix), T("Fix", "رفع مشکل"))
    ];

    /// <summary>On the bit tab: the prompts as cards side by side.</summary>
    [Parameter] public bool Wide { get; set; }

    private bool IsSelected(string group) => Store.PromptGroup == group;

    private string CopyLabel(ExtensionPrompt prompt) => T($"Copy “{prompt.Title.En}”", $"کپی «{prompt.Title.Fa}»");

    private string HideLabel(ExtensionPrompt prompt) => T($"Hide “{prompt.Title.En}” for good", $"پنهان کردن «{prompt.Title.Fa}» برای همیشه");

    private List<ExtensionPrompt> Shown => [.. Prompts.Where(prompt => Hidden.Contains(ExtensionSamples.PromptCard(prompt.Key)) is false)];

    private List<ExtensionPrompt> Visible => [.. Shown.Where(prompt => Store.PromptGroup is "" || prompt.Group.ToString() == Store.PromptGroup)];
}
