using Bit.Fabric.Workbench.Components.Pages.Site;

namespace Bit.Fabric.WorkbenchTests.Features.Catalog;

/// <summary>The site's pages in the data states of a view.</summary>
[TestClass, TestCategory("IntegrationTest")]
public class SitePagesShowTheirStatesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("app-home")]
    [DataRow("app-releases")]
    public async Task APageThatLoads_Should_ShowItsFrame_BeforeItsData(string pageKey)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();

        var html = await client.GetStringAsync($"preview/{pageKey}?data=loading", TestContext.CancellationToken).WaitAsync(TimeSpan.FromSeconds(20), TestContext.CancellationToken);

        Assert.Contains("class=\"top-bar\"", html);
    }

    [TestMethod]
    public async Task InTheEmptyState_TheSite_Should_HaveNoStories()
    {
        var state = new WorkbenchScenarioState();
        state.Set(new WorkbenchScenario { Data = WorkbenchDataState.Empty });

        Assert.IsNull(await new WorkbenchReleaseNotesController(state).GetStories("en", TestContext.CancellationToken));
    }
}
