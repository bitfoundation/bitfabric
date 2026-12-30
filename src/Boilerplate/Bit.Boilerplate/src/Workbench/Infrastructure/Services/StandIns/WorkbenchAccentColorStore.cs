namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// The store behind bit's accent switcher in a view: the view's accent setting comes first, and an accent picked on
/// the page is kept with what the view's device keeps, so it survives reloads and reaches screenshots.
/// </summary>
public sealed class WorkbenchAccentColorStore(WorkbenchDeviceStore deviceStore, WorkbenchScenarioState scenarioState) : IBitAccentColorStore
{
    private const string AccentItem = "accent";

    /// <summary>The view's accent setting when it has one, otherwise the accent last picked on the page.</summary>
    public Task<string?> GetAccentAsync() => Task.FromResult(scenarioState.Scenario.Accent ?? deviceStore.Items.GetValueOrDefault(AccentItem));

    public Task SetAccentAsync(string accent)
    {
        // The view's own accent setting is not a pick, so it isn't stored.
        if (string.Equals(accent, scenarioState.Scenario.Accent, StringComparison.OrdinalIgnoreCase) is false)
        {
            deviceStore.SetItem(AccentItem, accent);
        }

        return Task.CompletedTask;
    }

    public Task RemoveAccentAsync()
    {
        deviceStore.SetItem(AccentItem, null);

        return Task.CompletedTask;
    }
}
