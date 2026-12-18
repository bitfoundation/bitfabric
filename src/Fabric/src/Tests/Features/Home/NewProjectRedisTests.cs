using Bit.Fabric.Client.Core.Components.Pages.NewProject;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// Redis on the new project page (bitfabric-internal/specs/getting-started.md, "Super technical"): on unless the visitor turns
/// it off, so the line carries --redis true, which bit CLI leaves off, and only turning it off goes into the link.
/// </summary>
[TestClass]
public class NewProjectRedisTests
{
    [TestMethod, TestCategory("FastTest")]
    public void Redis_Should_BeOnByDefault_AndTurningItOff_Should_LeaveItOutOfTheLine()
    {
        var state = new NewProjectState();
        state.Restore(key => key is "name" ? "Bluebird" : null);

        Assert.Contains(" --redis true ", state.Answers.BitNewArguments);
        Assert.DoesNotContain("redis=", state.Answers.ShareLink);

        state.SetTemplateOption("redis", "false");

        Assert.DoesNotContain("--redis", state.Answers.BitNewArguments);
        Assert.Contains("redis=false", state.Answers.ShareLink);
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow("off", "false")]
    [DataRow("false", "false")]
    [DataRow("on", "true")]
    [DataRow("maybe", "true")]
    [DataRow(null, "true")]
    public void ALinksRedis_Should_SetIt_AndAnythingElse_Should_KeepItOn(string? redis, string expected)
    {
        var state = new NewProjectState();
        state.Restore(key => key is "redis" ? redis : null);

        Assert.AreEqual(expected, state.Answers.Option("redis"));
    }
}
