namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>One value of a page switch, with the resource key of its label.</summary>
public sealed record WorkbenchPageSwitchOption(string Value, string TextKey)
{
    /// <summary>What the app's router would read from the address, such as another product's Id, in place of the page's own (See <see cref="WorkbenchPageInfo.RouteValues"/>).</summary>
    public IReadOnlyDictionary<string, object?> RouteValues { get; init; } = new Dictionary<string, object?>();

    /// <summary>What the app's page reads from the query of its address, such as a search, which the view's address then has too.</summary>
    public IReadOnlyDictionary<string, string?> Query { get; init; } = new Dictionary<string, string?>();
}
