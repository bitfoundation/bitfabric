namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>Hands a scenario a view changed by itself (a theme or language picked in the app's chrome) to the shell.</summary>
public partial class WorkbenchScenarioReporter
{
    [AutoInject] private IJSRuntime jsRuntime = default!;
    [AutoInject] private NavigationManager navigationManager = default!;
    [AutoInject] private WorkbenchScenarioState scenarioState = default!;

    /// <summary><paramref name="isApplied"/> false asks for a reload with the new scenario instead of updating the address in place.</summary>
    public async Task Report(WorkbenchScenario scenario, bool isApplied = true)
    {
        scenarioState.Set(scenario);

        var pageKey = new Uri(navigationManager.Uri).Segments[^1].Trim('/');
        var paneId = WorkbenchUrls.ReadQuery(navigationManager.Uri, WorkbenchUrls.PaneQueryKey);

        try
        {
            await jsRuntime.InvokeVoidAsync("workbench.reportScenario", WorkbenchUrls.Preview(pageKey, scenario, paneId), scenario.ToQueryString(), isApplied);
        }
        catch (JSDisconnectedException)
        {
            // The tab was closed or reloaded, so there is no shell left to tell.
        }
    }
}
