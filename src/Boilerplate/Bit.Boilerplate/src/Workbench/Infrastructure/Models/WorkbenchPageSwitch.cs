namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>A case only one page has, like how many items it lists; its first option is the default.</summary>
public sealed record WorkbenchPageSwitch(string Key, string NameKey, WorkbenchPageSwitchOption[] Options)
{
    public WorkbenchPageSwitchOption Default => Options[0];

    /// <summary>What a value of none of the options gives the app's router, such as the number of a product a link named; null when it means nothing.</summary>
    public Func<string, IReadOnlyDictionary<string, object?>?>? ReadValue { get; init; }

    /// <summary>The option the scenario picks, or the default one.</summary>
    public WorkbenchPageSwitchOption Resolve(WorkbenchScenario scenario)
    {
        var value = scenario.GetSwitch(Key);

        return Options.FirstOrDefault(o => o.Value == value) ?? (value is not null && ReadValue?.Invoke(value) is { } routeValues ? Default with { RouteValues = routeValues } : Default);
    }
}
