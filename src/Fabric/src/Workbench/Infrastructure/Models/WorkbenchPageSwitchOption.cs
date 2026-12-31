namespace Bit.Fabric.Workbench.Infrastructure.Models;

/// <summary>One value of a page switch, with the resource key of its label.</summary>
public sealed record WorkbenchPageSwitchOption(string Value, string TextKey)
{
    /// <summary>What the app's page reads from the query of its address, such as the user it opens, which the view's address then has too.</summary>
    public IReadOnlyDictionary<string, string?> Query { get; init; } = new Dictionary<string, string?>();
}
