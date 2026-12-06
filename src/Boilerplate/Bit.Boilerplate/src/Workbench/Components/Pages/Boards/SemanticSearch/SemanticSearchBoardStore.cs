namespace Boilerplate.Workbench.Components.Pages.Boards.SemanticSearch;

/// <summary>
/// The search the reader picked in the semantic search board's distance visual, an index into SemanticSearchFacts.Queries.
/// It is saved, so a reload shows the visual as it was left.
/// </summary>
[BlexStore(Name = "semantic-search-board", Persist = true)]
public partial class SemanticSearchBoardStore
{
    [BlexState] private int _query;

    [BlexAction] private void OnSetQuery(int query) => Query = query;
}
