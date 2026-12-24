using Bit.BlazorUI;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;
using Bunit;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// "Must it keep working without internet?" on the new project page (bitfabric-internal/specs/getting-started.md, The
/// wizard): off until the visitor turns it on, which warns of its cost and puts the template's offlineDb in the line.
/// </summary>
[TestClass]
public class NewProjectOfflineTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    [DataRow("on", true)]
    [DataRow("yes", false)]
    [DataRow(null, false)]
    public void ALinksOffline_Should_TurnItOn_AndAnythingElse_Should_LeaveItOff(string? offline, bool expected)
    {
        var state = new NewProjectState();
        state.Restore(key => key is "offline" ? offline : null);

        Assert.AreEqual(expected, state.Answers.IsOffline);
        Assert.AreEqual(expected, state.Answers.ShareLink.Contains("offline=on"));
    }

    /// <summary>The Options step shows the switch with nothing to unfold, and the technical choices no longer ask it.</summary>
    [TestMethod, TestCategory("UITest")]
    public async Task TurningOfflineOn_Should_ShowTheWarning_AndPutItInTheLine()
    {
        await using var server = new LandingTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var state = new NewProjectState();
        state.Restore(key => key is "name" ? "Bluebird" : null);
        state.PickComputer(NewProjectComputer.Linux);

        var options = RenderStep(2);
        Assert.IsFalse(OfflineSwitches(options).Single().Instance.Value);
        Assert.IsEmpty(options.FindComponents<BitMessage>());

        OfflineSwitches(options).Single().Find("[role=switch]").Click();

        options.WaitForAssertion(() => Assert.Contains(LandingStrings.NewProjectOfflineWarning, string.Concat(options.FindComponent<BitMessage>().Nodes.Select(node => node.TextContent))));
        Assert.IsTrue(OfflineSwitches(options).Single().Instance.Value);

        state.ShowMore(true);
        var getIt = RenderStep(4);

        Assert.Contains("--offlineDb yes", getIt.Find("code.np-line-text").TextContent);
        Assert.IsEmpty(OfflineSwitches(getIt));

        IRenderedComponent<CascadingValue<NewProjectState>> RenderStep(int step) => ctx.Render<CascadingValue<NewProjectState>>(parameters => parameters
            .Add(p => p.Value, state)
            .AddChildContent<NewProjectStep>(part => part.Add(p => p.Step, step)));
    }

    private static IEnumerable<IRenderedComponent<BitToggle>> OfflineSwitches(IRenderedComponent<CascadingValue<NewProjectState>> step) =>
        step.FindComponents<BitToggle>().Where(toggle => toggle.Instance.Label == LandingStrings.NewProjectOfflineLabel);
}
