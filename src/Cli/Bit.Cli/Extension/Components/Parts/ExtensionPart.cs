using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Bit.Cli.Extension.Components.Parts;

/// <summary>A part of the pages that follows what VS Code tells bit: the AI extensions installed, the theme and the settings.</summary>
public abstract class ExtensionPart : ComponentBase, IDisposable
{
    [Inject] protected VsCodeHost Host { get; set; } = default!;

    [Inject] protected ExtensionProject Project { get; set; } = default!;

    [Inject] protected ExtensionActions Actions { get; set; } = default!;

    [Inject] protected IStringLocalizer<ExtensionStrings> L { get; set; } = default!;

    /// <summary>The compact form of the view in the side bar, rather than the bit tab's.</summary>
    [Parameter] public bool Compact { get; set; }

    protected VsCodeState State => Host.State;

    protected AiOption? Ai => AiCatalog.Current(Project.PickedAi, State);

    protected override void OnInitialized()
    {
        Host.Changed += OnChanged;
        Actions.Changed += OnChanged;
    }

    private void OnChanged() => _ = InvokeAsync(StateHasChanged);

    public virtual void Dispose()
    {
        Host.Changed -= OnChanged;
        Actions.Changed -= OnChanged;
        GC.SuppressFinalize(this);
    }
}
