namespace Boilerplate.Workbench.Components.Pages.Boards.ApiOData;

/// <summary>
/// What the reader sets in the API Controllers and OData board's query builder: the options it adds to the request, the page
/// it asks for, and whether it asks for more rows than the server allows. It is saved, so a reload shows the request as it was left.
/// </summary>
[BlexStore(Name = "api-odata-board", Persist = true)]
public partial class ApiODataBoardStore
{
    [BlexState] private bool _filter = true;
    [BlexState] private bool _sort = true;
    [BlexState] private bool _select;
    [BlexState] private bool _tooMany;
    // From 1.
    [BlexState] private int _page = 1;

    [BlexAction] private void OnSetFilter(bool filter) => Filter = filter;

    [BlexAction] private void OnSetSort(bool sort) => Sort = sort;

    [BlexAction] private void OnSetSelect(bool select) => Select = select;

    [BlexAction] private void OnSetTooMany(bool tooMany) => TooMany = tooMany;

    [BlexAction] private void OnSetPage(int page) => Page = page;
}
