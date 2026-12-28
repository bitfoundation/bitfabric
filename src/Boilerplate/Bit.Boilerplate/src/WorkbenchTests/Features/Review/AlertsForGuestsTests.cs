using Bunit;

namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// Who hears the agents: the user on this machine and a guest they invited, never another visitor. The notifiers run in
/// memory, and the browser's calls they make are counted. Not in parallel, as every notifier hears the whole review.
/// </summary>
[TestClass, TestCategory("IntegrationTest"), DoNotParallelize]
public class AlertsForGuestsTests
{
    private const string AgentName = "Claude Code";

    private static int Vibrations(BunitContext ctx) => ctx.JSInterop.Invocations.Count(i => i.Identifier.EndsWith("vibrate", StringComparison.OrdinalIgnoreCase));

    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, 0)]
    public async Task AnAgentsReply_Should_BeHeardByAGuestWhoCanMuteIt(bool isInvited, int expected)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;

        await using var reviewer = await WorkbenchTestReviewer.Open(server);
        var id = await reviewer.Comment(server, "theme", "Bigger corners");

        await using var ctx = WorkbenchBunit.Create(isLocal: false, server: server, isInvited: isInvited);
        var session = await ctx.OpenReview("Phone");

        ctx.Render<ReplyNotifier>();
        Assert.HasCount(expected, ctx.Render<SoundToggle>().FindAll("button"));

        await server.Agent.Reply(AgentName, id, "Bigger now", CancellationToken.None);
        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(session.Threads.FirstOrDefault(t => t.Id == id)), t => t?.Messages.Length == 2);

        // What must not come is waited for a moment.
        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(Vibrations(ctx)), count => count == expected);
        await Task.Delay(300, CancellationToken.None);

        Assert.AreEqual(expected, Vibrations(ctx));
    }

    [TestMethod]
    public async Task AStepThatWaitsForTheUserAgain_Should_RingAgain()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        var agent = server.Services.GetRequiredService<WorkbenchProgressAgent>();

        await using var ctx = WorkbenchBunit.Create(server: server);
        var session = await ctx.OpenReview("Sarah");
        ctx.Render<ProgressNotifier>();

        var (id, _) = await agent.Create(AgentName, new(null, "Deploy", null, null, [new("vm", "Get a server", "you", "doing", null, null)], null, null, null, null), CancellationToken.None);

        Task Rings(int times) => WorkbenchTestReviewer.WaitFor(() => Task.FromResult(Vibrations(ctx)), count => count == times);
        Task Set(string status) => agent.Update(AgentName, id!, new(null, null, null, null, [new("vm", null, null, status, null, null)], null, null, null, null), CancellationToken.None);

        await Rings(1);

        await Set("todo");
        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(session.Tasks.FirstOrDefault(t => t.Id == id)), task => task?.StepsForYou.Any() is false);
        await Set("doing");

        await Rings(2);
    }
}
