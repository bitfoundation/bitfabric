namespace Boilerplate.Workbench.Components.Pages.Audit;

/// <summary>What the admin changes on the Products page: its search, and the product whose history is open.</summary>
[BlexStore(Name = "audit-products", Persist = true)]
public partial class ProductHistoryStore
{
    [BlexState] private string? _search;
    [BlexState] private string? _historyId;

    [BlexAction] private void OnSearchFor(string? text) => Search = text;

    [BlexAction] private void OnOpenHistory(string? productId) => HistoryId = productId;
}
