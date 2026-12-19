using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// Redis on the new project page (bitfabric-internal/specs/getting-started.md, "Super technical"): on for a real product
/// unless the visitor turns it off, so the line carries --redis true, which bit CLI leaves off, and off for a quick try, which
/// then needs no container engine. Only the visitor's own change goes into the link.
/// </summary>
[TestClass]
public class NewProjectRedisTests
{
    [TestMethod, TestCategory("FastTest")]
    public void Redis_Should_BeOnForARealProduct_AndTurningItOff_Should_LeaveItOutOfTheLine()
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
    public void AQuickTry_Should_LeaveRedisOff_AndNeedNoContainers_UnlessTheVisitorTurnsItOn()
    {
        var state = new NewProjectState();
        state.Restore(key => key is "name" ? "Bluebird" : null);
        state.Aim(NewProjectGoal.Try);

        Assert.AreEqual("false", state.Answers.Option("redis"));
        Assert.DoesNotContain("--redis", state.Answers.BitNewArguments);
        Assert.DoesNotContain("redis=", state.Answers.ShareLink);
        Assert.IsFalse(state.Answers.NeedsContainers, "A quick try takes SQLite and no Redis, so nothing runs in a container.");

        state.SetTemplateOption("redis", "true");

        Assert.Contains(" --redis true ", state.Answers.BitNewArguments);
        Assert.Contains("redis=true", state.Answers.ShareLink);
        Assert.IsTrue(state.Answers.NeedsContainers);
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow(null, "off", "false")]
    [DataRow(null, "false", "false")]
    [DataRow(null, "on", "true")]
    [DataRow(null, "maybe", "true")]
    [DataRow(null, null, "true")]
    [DataRow("try", null, "false")]
    [DataRow("try", "maybe", "false")]
    [DataRow("try", "on", "true")]
    public void ALinksRedis_Should_SetIt_AndAnythingElse_Should_FollowTheGoal(string? goal, string? redis, string expected)
    {
        var state = new NewProjectState();
        state.Restore(key => key switch { "goal" => goal, "redis" => redis, _ => null });

        Assert.AreEqual(expected, state.Answers.Option("redis"));
    }
}
