namespace Bit.Fabric.Workbench.Components.Pages.Boards.Deployments;

/// <summary>The factors the reader turned on, by key; a deployment lights up when it has every one of them.</summary>
[BlexStore(Name = "deployments-board", Persist = true)]
public partial class DeploymentsBoardStore
{
    [BlexState] private HashSet<string> _on = [];
    [BlexState] private bool _hidesTheRest;
    [BlexState] private bool _matchesAny;

    [BlexAction] private void OnToggle(string key) => On = On.Contains(key) ? [.. On.Where(k => k != key)] : [.. On, key];

    [BlexAction] private void OnClear() => On = [];

    [BlexAction] private void OnHideTheRest(bool hides) => HidesTheRest = hides;

    [BlexAction] private void OnMatchAny(bool any) => MatchesAny = any;
}
