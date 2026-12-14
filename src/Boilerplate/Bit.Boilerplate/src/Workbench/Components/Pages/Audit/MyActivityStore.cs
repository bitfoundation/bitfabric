namespace Boilerplate.Workbench.Components.Pages.Audit;

/// <summary>What the user changes on their activity page: which rows it shows, and how many of them.</summary>
[BlexStore(Name = "audit-mine", Persist = true)]
public partial class MyActivityStore
{
    // all, changes or security.
    [BlexState] private string? _filter;
    // How many rows are shown beyond the first page.
    [BlexState] private int _more;

    [BlexAction]
    private void OnPick(string? filter)
    {
        Filter = filter;
        More = 0;
    }

    [BlexAction] private void OnShowMore(int more) => More = more;
}
