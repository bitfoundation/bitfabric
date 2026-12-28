using Microsoft.Extensions.DependencyInjection;

namespace Boilerplate.WorkbenchTests.Features.Progress;

/// <summary>
/// The agent learns which lines the user took off a task's activity. It reads its own words back with them, while the user's
/// words are gone from the task with the line.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class ProgressRemovedLinesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AMessageTheUserTakesBack_Should_ReachTheAgentWithoutItsText()
    {
        const string text = "The password is hunter2";

        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();
        var agent = server.Services.GetRequiredService<WorkbenchProgressAgent>();
        var (id, _) = await agent.Create("Claude Code", new(null, "Deploy", null, null, null, null, null, null, "Started"), TestContext.CancellationToken);

        await using var user = await WorkbenchTestReviewer.Open(server);
        var task = (await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(user.Session.Tasks.FirstOrDefault(t => t.Id == id)), t => t is { Feed.Length: 1 }))!;

        await user.Change(session =>
        {
            Assert.IsTrue(session.SendMessage(task, text, "Sarah"));
            Assert.IsTrue(session.RemoveEntry(task, session.Tasks.Single(t => t.Id == id).Feed.Single(e => e.Kind is WorkbenchProgressEntryKind.Message).Id, "Sarah"));
            Assert.IsTrue(session.RemoveEntry(task, task.Feed.Single().Id, "Sarah"));
        });

        await WorkbenchTestReviewer.WaitFor(() => agent.GetTask(id!, TestContext.CancellationToken), t => t!.Removed.Length == 2);

        var answer = await client.GetStringAsync($"api/progress/{id}/wait?cursor=0&agent=Claude%20Code", TestContext.CancellationToken);
        var events = JsonNode.Parse(answer)!["events"]!.AsArray();

        Assert.AreSequenceEqual(new[] { "removed-line", "removed-line" }, events.Select(e => (string?)e!["kind"]).ToArray(), "The agent still learns of both.");
        Assert.DoesNotContain(text, answer);
        Assert.AreEqual("Started", (string?)events[1]!["text"], "A line of its own comes with its words.");
        Assert.DoesNotContain(e => e.Text.Contains(text, StringComparison.Ordinal), (await agent.GetTask(id!, TestContext.CancellationToken))!.Removed);
    }

    [TestMethod]
    public async Task TheLineOfAFinishedStep_Should_StayUntilTheAgentHasReadIt()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        var agent = server.Services.GetRequiredService<WorkbenchProgressAgent>();
        var (id, _) = await agent.Create("Claude Code", new(null, "Deploy", null, null, [new("token", "Create an API token", "you", "doing", null, null)], null, null, null, null), TestContext.CancellationToken);

        await using var user = await WorkbenchTestReviewer.Open(server);
        var task = (await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(user.Session.Tasks.FirstOrDefault(t => t.Id == id)), t => t is not null))!;

        await user.Change(session =>
        {
            Assert.IsTrue(session.CompleteStep(task, "token", "Sarah"));
            Assert.IsFalse(session.RemoveEntry(task, session.Tasks.Single(t => t.Id == id).Feed.Single().Id, "Sarah"));
        });

        var (_, _, events, _) = (await WorkbenchTestReviewer.WaitFor(() => agent.Wait("Claude Code", id!, 0, TimeSpan.FromSeconds(5), TestContext.CancellationToken), answer => answer?.Events.Count > 0))!.Value;

        Assert.AreEqual((WorkbenchProgressEntryKind.Step, "token"), (events.Single().Kind, events.Single().RefId));
    }
}
