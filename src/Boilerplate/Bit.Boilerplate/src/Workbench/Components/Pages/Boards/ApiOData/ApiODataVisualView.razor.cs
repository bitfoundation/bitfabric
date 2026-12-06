namespace Boilerplate.Workbench.Components.Pages.Boards.ApiOData;

/// <summary>A visual among the API Controllers and OData guide's text (<see cref="ApiODataVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class ApiODataVisualView
{
    private const int PageSize = 10;

    [AutoInject] private ApiODataBoardStore store = default!;

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private static ApiODataQueryFacts Facts => ApiODataFacts.Query;

    private int Skip => (Math.Clamp(store.Page, 1, 3) - 1) * PageSize;

    private string Url
    {
        get
        {
            List<string> options = [];
            if (store.Filter) options.Add($"$filter={Facts.Filter}");
            if (store.Sort) options.Add($"$orderby={Facts.OrderBy}");
            options.Add($"$top={(store.TooMany ? 500 : PageSize)}");
            options.Add($"$skip={Skip}");
            if (store.Select) options.Add($"$select={Facts.Select}");
            return $"GET {Facts.Path}?{string.Join("&", options)}";
        }
    }

    // A slot per clause, so the box keeps its height: a null clause is one the request leaves out.
    private (string? Sql, string Missing)[] Sql =>
    [
        (store.Select ? Facts.SelectSql : Facts.AllColumnsSql, ""),
        (Facts.FromSql, ""),
        (store.Filter ? Facts.FilterSql : null, "no $filter: every row"),
        (store.Sort ? Facts.OrderBySql : null, "no $orderby: no set order"),
        ($"LIMIT {PageSize} OFFSET {Skip}", "")
    ];

    private string Answer => store.TooMany
        ? "400 Bad Request: the limit of '100' for Top query has been exceeded."
        : $"{Facts.RowsName} {Skip + 1} to {Skip + PageSize}, as JSON{(store.Select ? $", each with only {Facts.Select.Replace(",", " and ")}" : null)}";

    private string Note => store.TooMany
        ? "Refused before the query runs: nothing reaches the database."
        : store.Sort is false && Skip > 0
            ? "Paging without $orderby: a row can show on two pages, or on none."
            : "One SQL statement; only this page leaves the database.";

    protected override void OnInitialized()
    {
        Subscribe(store);
    }
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class ApiODataVisuals
{
    /// <summary>A request the reader builds option by option, the SQL it becomes and what comes back.</summary>
    public const string Query = "query";

    /// <summary>Returning the query against reading its rows first: what each reads from the database.</summary>
    public const string Fast = "fast";

    /// <summary>A paged action's steps: filter and sort, count, page, answer.</summary>
    public const string Paged = "paged";

    /// <summary>A client page, the Shared interface and the server's controller, and the request between them.</summary>
    public const string Proxy = "proxy";

    /// <summary>The layers a request passes, each narrowing what the client can get.</summary>
    public const string Security = "security";
}
