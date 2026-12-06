namespace Bit.Fabric.Workbench.Components.Pages.Boards.DocsFindings;

/// <summary>
/// The defects the founder ticks to fix on the docs findings board, by their ids (DocsFindingsFacts.Defects), in the order
/// ticked. Named board-{the board's id}, it is written to the board's file each time it saves, and its Submit bar keeps it
/// there as final (the boards skill). It holds the picks alone.
/// </summary>
[BlexStore(Name = "board-docs-findings", Persist = true)]
public partial class DocsFindingsPicksStore
{
    [BlexState] private string[] _fixes = [];

    [BlexAction] private void OnToggle(string id) => Fixes = Fixes.Contains(id) ? [.. Fixes.Where(fix => fix != id)] : [.. Fixes, id];
}
