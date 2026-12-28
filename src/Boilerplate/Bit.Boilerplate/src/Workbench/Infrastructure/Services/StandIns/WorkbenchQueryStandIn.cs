namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// A stand-in whose reads take the OData query a page adds with WithQuery: each WithQuery gets a copy that carries its own
/// query, as the app's client does, and <see cref="Paged"/> runs it over sample rows (See WorkbenchODataQuery).
/// </summary>
public abstract class WorkbenchQueryStandIn(WorkbenchScenarioState scenarioState, string sources)
    : WorkbenchStandIn(scenarioState, sources), IAppController, ICloneable
{
    private AppQueryStringCollection query = new();

    protected PagedResponse<T> Paged<T>(IEnumerable<T> rows) => WorkbenchODataQuery.Apply(rows, query);

    /// <summary>An option of the query, such as <c>$skip</c>, for a read whose name in the scenario depends on it.</summary>
    protected string? QueryOption(string key) => query.TryGetValue(key, out var value) ? value?.ToString() : null;

    protected static PagedResponse<T> NoRows<T>() => new([], 0);

    public void AddQueryString(string key, object? value) => query[key] = value;

    public void AddQueryStrings(Dictionary<string, object?> queryString)
    {
        foreach (var (key, value) in queryString)
        {
            query[key] = value;
        }
    }

    public object Clone()
    {
        var clone = (WorkbenchQueryStandIn)MemberwiseClone();
        clone.query = new();
        clone.AddQueryStrings(query);
        return clone;
    }
}
