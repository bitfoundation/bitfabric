using Microsoft.Extensions.DependencyInjection;

namespace Boilerplate.WorkbenchTests.Features.Progress;

/// <summary>
/// A guest, whose browser an invite link was opened in, can answer an agent's task from elsewhere: the agent is told that it was a
/// guest, and what the task shows is taken off it on this computer only.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class ProgressGuestTests
{
    public TestContext TestContext { get; set; } = default!;

    private static Task<WorkbenchProgressTask?> Seen(WorkbenchTestReviewer reviewer, string id, Func<WorkbenchProgressTask, bool>? condition = null) =>
        WorkbenchTestReviewer.WaitFor(() => Task.FromResult(reviewer.Session.Tasks.FirstOrDefault(t => t.Id == id)), t => t is not null && condition?.Invoke(t) is not false);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task WhatAGuestDoesOnATask_Should_ReachTheAgentMarkedAsAGuests(bool isGuest)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();
        var agent = server.Services.GetRequiredService<WorkbenchProgressAgent>();
        var (id, _) = await agent.Create("Claude Code", new(null, "Deploy", null, null, [new("vm", "Get a server", "you", "doing", null, null)], null, null, [new("go", "Go ahead?", null, "confirm", null, null)], null), TestContext.CancellationToken);

        // Both go by the name the page gives someone who typed none.
        await using var reviewer = await WorkbenchTestReviewer.Open(server, isLocal: isGuest is false, isInvited: isGuest);
        var task = (await Seen(reviewer, id!))!;

        await reviewer.Change(session =>
        {
            Assert.IsTrue(session.Answer(task, "go", [WorkbenchProgressDocument.Yes], null, "You"));
            Assert.IsTrue(session.CompleteStep(task, "vm", "You"));
            Assert.IsTrue(session.SendMessage(task, "Go on", "You"));
            Assert.IsTrue(session.SubmitBoard(task, "some-board", "Some board", "You"));
        });

        await WorkbenchTestReviewer.WaitFor(() => agent.GetTask(id!, TestContext.CancellationToken), t => t!.Feed.Length == 4);

        var events = (await client.GetFromJsonAsync<JsonObject>($"api/progress/{id}/wait?cursor=0&agent=Claude%20Code", TestContext.CancellationToken))!["events"]!.AsArray();

        Assert.AreSequenceEqual(new (string?, bool?)[] { ("answer", isGuest), ("step", isGuest), ("message", isGuest), ("board", isGuest) }, events.Select(e => ((string?)e!["kind"], (bool?)e["guest"])).ToArray());

        var ask = (await client.GetFromJsonAsync<JsonObject>($"api/progress/{id}", TestContext.CancellationToken))!["asks"]![0]!;

        Assert.AreEqual(isGuest, (bool?)ask["answer"]!["guest"], "An agent that reads the whole task learns it too.");
    }

    [TestMethod]
    public async Task ATasksNotesAndLines_Should_BeRemovedOnThisComputerOnly()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        var agent = server.Services.GetRequiredService<WorkbenchProgressAgent>();
        var (id, _) = await agent.Create("Claude Code", new(null, "Deploy", null, null, null, [new("keys", "warning", "Never paste keys here.")], null, null, "Started"), TestContext.CancellationToken);

        await using var owner = await WorkbenchTestReviewer.Open(server);
        await using var guest = await WorkbenchTestReviewer.Open(server, isLocal: false, name: "Phone", isInvited: true);

        var task = (await Seen(guest, id!, t => t.Feed.Length == 1))!;

        Assert.IsTrue(guest.Session.CanAnswer(task), "A guest can still act on it.");
        Assert.IsFalse(guest.Session.CanRemoveItems(task));

        await guest.Change(session =>
        {
            Assert.IsFalse(session.RemoveNote(task, "keys", "Phone"));
            Assert.IsFalse(session.RemoveEntry(task, task.Feed.Single().Id, "Phone"));
        });

        await Seen(owner, id!);

        Assert.IsTrue(owner.Session.CanRemoveItems(task));

        await owner.Change(session => Assert.IsTrue(session.RemoveNote(task, "keys", "Sarah")));
        await WorkbenchTestReviewer.WaitFor(() => agent.GetTask(id!, TestContext.CancellationToken), t => t!.Notes.Length == 0);

        Assert.HasCount(1, (await agent.GetTask(id!, TestContext.CancellationToken))!.Feed);
    }
}
