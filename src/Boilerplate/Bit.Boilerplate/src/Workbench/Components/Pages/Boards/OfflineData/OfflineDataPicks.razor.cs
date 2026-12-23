namespace Boilerplate.Workbench.Components.Pages.Boards.OfflineData;

/// <summary>A few names to pick one of, in the offline data guide's visuals.</summary>
public partial class OfflineDataPicks
{
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyList<string> Names { get; set; } = [];

    /// <summary>The picked name's index, -1 when it is in another group.</summary>
    [Parameter, EditorRequired] public int Picked { get; set; }

    [Parameter, EditorRequired] public EventCallback<int> OnPick { get; set; }

    /// <summary>False for a visual with one group, whose names say what they are.</summary>
    [Parameter] public bool ShowLabel { get; set; } = true;
}
