namespace Boilerplate.Workbench.Components.Pages.Audit;

/// <summary>What the admin changes on the activity log: its search and filters, and the row whose details are open.</summary>
[BlexStore(Name = "audit-log", Persist = true)]
public partial class ActivityLogStore
{
    [BlexState] private string? _search;
    // The person's email, the kind of item, the kind of action and the period; null for any.
    [BlexState] private string? _person;
    [BlexState] private string? _kind;
    [BlexState] private string? _action;
    [BlexState] private string? _period;
    // One item's rows only, as a product's history opens the log.
    [BlexState] private string? _itemId;
    [BlexState] private string? _itemTitle;
    [BlexState] private int? _selectedId;

    [BlexAction] private void OnSearchFor(string? text) => Search = text;

    [BlexAction] private void OnPickPerson(string? person) => Person = person;

    [BlexAction] private void OnPickKind(string? kind) => Kind = kind;

    [BlexAction] private void OnPickAction(string? action) => Action = action;

    [BlexAction] private void OnPickPeriod(string? period) => Period = period;

    [BlexAction]
    private void OnClearItem()
    {
        ItemId = null;
        ItemTitle = null;
    }

    [BlexAction] private void OnSelect(int? id) => SelectedId = id;
}
