namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

/// <summary>
/// The view's scenario as the monitoring samples read it: every read follows the view's data state, so the Loading, Empty,
/// Error, Mixed and Slow switches reach the app's pages, every write waits as a save to a server would, and the projects
/// page's Projects switch adds an agency's apps.
/// </summary>
public sealed class WorkbenchMonitoringScenario(WorkbenchScenarioState scenarioState, TimeZoneService timeZoneService) : IMonitoringSampleScenario
{
    /// <summary>The projects page's switch that picks how many projects the team has.</summary>
    public const string AmountSwitch = "amount";

    public async Task<T> Load<T>(string source, Func<T> live, Func<T> empty, CancellationToken cancellationToken)
    {
        try
        {
            return await scenarioState.Load(source, live, empty, cancellationToken);
        }
        catch (WorkbenchSimulatedException exception)
        {
            // The failure the app's client raises when its server doesn't answer, so the app's page handles it as it would.
            throw new Bit.Fabric.Shared.Infrastructure.Exceptions.TransientException(AppStrings.TransientException, exception);
        }
    }

    public Task Save(CancellationToken cancellationToken) => scenarioState.Save(cancellationToken);

    public Task<T> Track<T>(Task<T> work) => scenarioState.Track(work);

    public bool HasAgency => scenarioState.Scenario.GetSwitch(AmountSwitch) is "many";

    public TimeZoneInfo TimeZone => timeZoneService.CurrentTimeZone;
}
