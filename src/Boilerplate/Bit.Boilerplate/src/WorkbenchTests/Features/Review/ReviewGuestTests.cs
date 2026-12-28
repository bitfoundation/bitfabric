using Bunit;
using TestContext = Microsoft.VisualStudio.TestTools.UnitTesting.TestContext;

namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// A guest is a browser elsewhere that an invite link was opened in. What they write reaches the agent marked as a guest's, as a
/// name is only what someone typed, and the comments kept in the review are deleted on this computer only.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class ReviewGuestTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AGuestsComment_Should_ReachTheAgentMarkedAsAGuests()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();

        await using var owner = await WorkbenchTestReviewer.Open(server);
        await using var guest = await WorkbenchTestReviewer.Open(server, isLocal: false, isInvited: true);

        var ownersId = await owner.Comment(server, "assistant", "Written on this computer");
        var guestsId = await guest.Comment(server, "assistant", "Written by a guest");

        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(guest.Session.Threads.Any(t => t.Id == ownersId)), seen => seen);
        await guest.Change(session => session.Reply(ownersId, "Reviewer", "A guest's reply"));
        await WorkbenchTestReviewer.WaitFor(() => server.Agent.GetThreads(TestContext.CancellationToken), threads => threads.Single(t => t.Id == ownersId).Messages.Length == 2);

        var comments = (await client.GetFromJsonAsync<JsonObject>("api/review?includeDone=true", TestContext.CancellationToken))!["comments"]!.AsArray();

        bool?[] GuestsOf(string id) => [.. comments.Single(c => (string?)c!["id"] == id)!["messages"]!.AsArray().Select(m => (bool?)m!["guest"])];

        Assert.AreSequenceEqual(new bool?[] { true }, GuestsOf(guestsId));
        Assert.AreSequenceEqual(new bool?[] { false, true }, GuestsOf(ownersId), "Each message tells it for itself.");
    }

    [TestMethod]
    public async Task AGuest_Should_NotDeleteACommentKeptInTheReview()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;

        await using var owner = await WorkbenchTestReviewer.Open(server);
        await using var guest = await WorkbenchTestReviewer.Open(server, isLocal: false, name: "Phone", isInvited: true);

        var id = await owner.Comment(server, "assistant", "Keep me", state: "{\"tab\":2}");

        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(guest.Session.Threads.Any(t => t.Id == id)), seen => seen);
        await guest.Change(session => session.Delete(id));

        // What the guest sends after it reaches the server after it.
        await guest.Comment(server, "assistant", "Sent after it");

        Assert.Contains(t => t.Id == id, await server.Agent.GetThreads(TestContext.CancellationToken));
        Assert.AreEqual("{\"tab\":2}", await owner.Session.ReadState(id), "Its page state stays with it.");

        await owner.Change(session => session.Delete(id));
        await WorkbenchTestReviewer.WaitFor(() => server.Agent.GetThreads(TestContext.CancellationToken), threads => threads.All(t => t.Id != id));

        Assert.IsNull(await owner.Session.ReadState(id));
    }

    [TestMethod]
    public async Task TheDeleteButton_Should_ShowOnThisComputerOnly()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        var page = WorkbenchPageCatalog.Find("theme")! with { Key = $"bunit-{Guid.NewGuid():N}" };

        await using var owner = await WorkbenchTestReviewer.Open(server);
        var id = await owner.Comment(server, page.Key, "Whose is it to delete?");

        foreach (var isLocal in new[] { true, false })
        {
            await using var ctx = WorkbenchBunit.Create(isLocal, server, isInvited: isLocal is false);
            var session = await ctx.OpenReview("Sarah");
            await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(session.Threads.Any(t => t.Id == id)), seen => seen);

            var cut = ctx.Render<ReviewPanel>(p => p.Add(x => x.Page, page).Add(x => x.ReviewerName, "Sarah").Add(x => x.SelectedThreadId, id));

            Assert.HasCount(1, cut.FindAll($"textarea[aria-label='{WorkbenchStrings.Reply}']"), "Both can answer it.");
            Assert.HasCount(isLocal ? 1 : 0, cut.FindAll($"button[aria-label='{WorkbenchStrings.DeleteComment}']"));
        }
    }
}
