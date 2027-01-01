using Bit.Fabric.LandingPage.Client.Infrastructure.Services;

namespace Bit.Fabric.Workbench.Components.Pages.Site;

/// <summary>A sample version of bit CLI for the site's install line, and none in the Empty and Error data states.</summary>
public sealed class WorkbenchBitCliInstallVersion(WorkbenchScenarioState scenarioState) : IBitCliInstallVersion
{
    public Task<string?> Get(CancellationToken cancellationToken)
        => Task.FromResult<string?>(scenarioState.Scenario.Data is WorkbenchDataState.Empty or WorkbenchDataState.Error ? null : "12.0.0");
}
