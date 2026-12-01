namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>An empty pane's way forward: why it is empty, and the prompt to give the AI, with a Copy button.</summary>
public partial class PromptLine
{
    [Parameter, EditorRequired] public string Message { get; set; } = default!;

    [Parameter, EditorRequired] public string Prompt { get; set; } = default!;
}
