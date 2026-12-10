using Bunit;
using Microsoft.JSInterop;
using Boilerplate.Workbench.Components;

namespace Boilerplate.WorkbenchTests.Features.Scenario;

/// <summary>A scenario a page changes by itself goes to the shell, unless the tab has closed meanwhile.</summary>
[TestClass, TestCategory("UnitTest")]
public class ReportScenarioTests
{
    [TestMethod]
    public async Task AClosedTab_Should_LeaveNoErrorBehind()
    {
        await using var ctx = WorkbenchBunit.Create();
        ctx.JSInterop.SetupVoid("workbench.reportScenario", _ => true).SetException(new JSDisconnectedException("The tab was closed."));

        var reporter = Render(ctx);

        await reporter.Report(new() { Theme = WorkbenchThemeMode.Dark });

        Assert.AreEqual(WorkbenchThemeMode.Dark, ctx.Services.GetRequiredService<WorkbenchScenarioState>().Scenario.Theme);
    }

    [TestMethod]
    public async Task AFailingShell_Should_StillReportItsError()
    {
        await using var ctx = WorkbenchBunit.Create();
        ctx.JSInterop.SetupVoid("workbench.reportScenario", _ => true).SetException(new JSException("The shell failed."));

        var reporter = Render(ctx);

        await Assert.ThrowsExactlyAsync<JSException>(() => reporter.Report(new() { Theme = WorkbenchThemeMode.Dark }));
    }

    private static ScenarioReporter Render(BunitContext ctx)
    {
        return ctx.Render<BlexProvider>(p => p.AddChildContent<ScenarioReporter>()).FindComponent<ScenarioReporter>().Instance;
    }

    private sealed class ScenarioReporter : WorkbenchComponentBase
    {
        public Task Report(WorkbenchScenario scenario) => InvokeAsync(() => ReportScenario(scenario));
    }
}
