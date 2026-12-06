namespace Boilerplate.Workbench.Components.Pages.Boards.ForceUpdate;

/// <summary>
/// What the reader sets in the force update board's minimum rule: the platform's minimum and the app's version, each an
/// index into ForceUpdateFacts. It is saved, so a reload shows the rule as it was left.
/// </summary>
[BlexStore(Name = "force-update-board", Persist = true)]
public partial class ForceUpdateBoardStore
{
    [BlexState] private int _minimum;
    [BlexState] private int _client;

    [BlexAction] private void OnSetMinimum(int minimum) => Minimum = minimum;

    [BlexAction] private void OnSetClient(int client) => Client = client;
}
