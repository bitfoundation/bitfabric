namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// The review's HTTP endpoints, the way an agent uses them: comments come from a reviewer's session through
/// the relay, as they do from a browser, and the agent answers over HTTP. Not in parallel: the agent last seen on the
/// review is one for the whole document.
/// </summary>
[TestClass, TestCategory("IntegrationTest"), DoNotParallelize]
public class ReviewApiTests
{
    public TestContext TestContext { get; set; } = default!;

    private WorkbenchTestServer server = default!;
    private HttpClient client = default!;
    private WorkbenchTestReviewer reviewer = default!;

    [TestInitialize]
    public async Task Initialize()
    {
        server = await WorkbenchTestsInitializer.SharedServer;
        client = server.CreateClient();
        reviewer = await WorkbenchTestReviewer.Open(server, name: "Sarah");
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        client.Dispose();
        await reviewer.DisposeAsync();
    }

    private async Task<JsonNode> GetReview(bool includeDone = false)
    {
        return JsonNode.Parse(await client.GetStringAsync(includeDone ? "api/review?includeDone=true" : "api/review", TestContext.CancellationToken))!;
    }

    private static JsonNode? CommentOf(JsonNode review, string id) => review["comments"]!.AsArray().FirstOrDefault(c => (string?)c!["id"] == id);

    [TestMethod]
    public async Task TheReview_Should_DescribeEachCommentsElementViewAndLinks()
    {
        var id = await reviewer.Comment(server, "assistant", "Make the header sticky", query: "?theme=dark&device=ipad-mini");

        var review = await GetReview();
        var comment = CommentOf(review, id)!;

        Assert.IsNotNull(comment);
        Assert.AreEqual("assistant", (string?)comment["page"]);
        Assert.AreEqual("open", (string?)comment["status"]);
        Assert.AreEqual("BitButton", (string?)comment["element"]!["component"]);
        Assert.AreEqual("Save", (string?)comment["element"]!["text"]);
        Assert.AreEqual("main button", (string?)comment["element"]!["selector"]);

        var view = comment["view"]!;

        Assert.IsFalse(string.IsNullOrEmpty((string?)view["device"]));
        Assert.AreEqual("dark", (string?)view["theme"]);

        var workbench = (string)comment["links"]!["workbench"]!;

        Assert.Contains("theme=dark", workbench);
        Assert.Contains("device=ipad-mini", workbench);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync(workbench, TestContext.CancellationToken)).StatusCode);
        Assert.IsFalse(string.IsNullOrEmpty((string?)comment["links"]!["screenshot"]));

        var message = comment["messages"]!.AsArray().Single()!;

        Assert.AreEqual(("reviewer", "Sarah", "Make the header sticky"), ((string?)message["from"], (string?)message["author"], (string?)message["text"]));
        var sequence = (await server.Agent.GetThreads(TestContext.CancellationToken)).Single(t => t.Id == id).Sequence;

        Assert.IsGreaterThanOrEqualTo(sequence, CursorOf(review["cursor"]!));
    }

    [TestMethod]
    public async Task ACommentThatIsDone_Should_OnlyBeListedWhenAskedFor()
    {
        var open = await reviewer.Comment(server, "theme", "Open one");
        var done = await reviewer.Comment(server, "theme", "Done one");

        await reviewer.Change(session => session.SetStatus(done, WorkbenchReviewStatus.Done));

        await WorkbenchTestReviewer.WaitFor(() => GetReview(includeDone: true), review => (string?)CommentOf(review, done)?["status"] == "done");

        var review = await GetReview();

        Assert.IsNotNull(CommentOf(review, open));
        Assert.IsNull(CommentOf(review, done));
        Assert.IsNotNull(CommentOf(await GetReview(includeDone: true), done));
    }

    [TestMethod]
    public async Task Wait_Should_AnswerAsSoonAsAReviewerComments()
    {
        var cursor = CursorOf((await GetReview())["cursor"]!);
        var stopwatch = Stopwatch.StartNew();

        var wait = client.GetStringAsync($"api/review/wait?cursor={cursor}&agent=Codex", TestContext.CancellationToken);

        var id = await reviewer.Comment(server, "assistant", "Shorter answers please");

        var answer = JsonNode.Parse(await wait.WaitAsync(TimeSpan.FromSeconds(20), TestContext.CancellationToken))!;

        // A comment made just before this one can answer the wait first; waiting again from its cursor brings this one.
        for (var attempt = 0; attempt < 3 && CommentsIn(answer).Contains(id) is false; attempt++)
        {
            answer = JsonNode.Parse(await client.GetStringAsync($"api/review/wait?cursor={answer["cursor"]}&agent=Codex", TestContext.CancellationToken))!;
        }

        Assert.Contains(id, CommentsIn(answer));
        Assert.IsGreaterThan(cursor, CursorOf(answer["cursor"]!));
        Assert.IsLessThan(TimeSpan.FromSeconds(20), stopwatch.Elapsed, "The wait answers when the comment arrives, not when it times out.");
    }

    [TestMethod]
    public async Task Wait_Should_NotAnswerForTheAgentsOwnChanges()
    {
        var id = await reviewer.Comment(server, "theme", "Bigger corners");
        var sequence = (await server.Agent.GetThreads(TestContext.CancellationToken)).Single(t => t.Id == id).Sequence;

        await server.Agent.Reply("Agent", id, "Done", TestContext.CancellationToken);
        await server.Agent.SetStatus("Agent", id, WorkbenchReviewStatus.Working, TestContext.CancellationToken);

        var (_, threads, _) = await server.Agent.Wait("Agent", sequence, TimeSpan.FromMilliseconds(400), TestContext.CancellationToken);

        Assert.DoesNotContain(t => t.Id == id, threads);

        await reviewer.Change(session => session.Reply(id, "Sarah", "Still too small"));

        var (_, woken, _) = await server.Agent.Wait("Agent", sequence, TimeSpan.FromSeconds(10), TestContext.CancellationToken);

        Assert.Contains(t => t.Id == id, woken, "A reviewer's reply wakes the agent.");
    }

    [TestMethod]
    public async Task AWaitingAgent_Should_HearOfACommentTheReviewerCloses()
    {
        var id = await reviewer.Comment(server, "theme", "Bigger corners");
        var sequence = (await server.Agent.GetThreads(TestContext.CancellationToken)).Single(t => t.Id == id).Sequence;

        await reviewer.Change(session => session.SetStatus(id, WorkbenchReviewStatus.Done));

        var (_, threads, _) = await server.Agent.Wait("Agent", sequence, TimeSpan.FromSeconds(10), TestContext.CancellationToken);

        Assert.AreEqual(WorkbenchReviewStatus.Done, threads.Single(t => t.Id == id).Status, "It needs no more work, which the agent on it has to hear.");

        var (_, first, _) = await server.Agent.Wait("Agent", 0, TimeSpan.FromMilliseconds(300), TestContext.CancellationToken);

        Assert.DoesNotContain(t => t.Id == id, first, "An agent that only starts has nothing to do about it.");
    }

    [TestMethod]
    public async Task ANameTheWorkbenchDoesNotKnow_Should_BeRefusedWithItsName()
    {
        var id = await reviewer.Comment(server, "theme", "Bigger corners");

        Assert.IsTrue((await client.PutAsJsonAsync($"api/review/{id}/tasks", new { tasks = new[] { new { text = "Find the token" } } }, TestContext.CancellationToken)).IsSuccessStatusCode);

        var answer = await client.PutAsJsonAsync($"api/review/{id}/tasks", new { items = new[] { new { text = "Find it" } } }, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Contains("items", await answer.Content.ReadAsStringAsync(TestContext.CancellationToken));
        Assert.HasCount(1, (await server.Agent.GetThreads(TestContext.CancellationToken)).Single(t => t.Id == id).Tasks, "The checklist stays.");
    }

    [TestMethod]
    public async Task AStatusTheWorkbenchDoesNotKnow_Should_BeRefusedWithTheOnesItKnows()
    {
        var id = await reviewer.Comment(server, "theme", "Smaller corners");

        foreach (var (address, known) in new[] { ($"api/review/{id}/status", "working"), ("api/review/pages/theme/status", "approved") })
        {
            var answer = await client.PostAsJsonAsync(address, new { status = "closed" }, TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.BadRequest, answer.StatusCode);
            Assert.Contains(known, await answer.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }
    }

    [TestMethod]
    public async Task Wait_Should_ReturnNothingOnceItTimesOut()
    {
        var (cursor, threads, _) = await server.Agent.Wait("Agent", long.MaxValue - 1, TimeSpan.FromMilliseconds(300), TestContext.CancellationToken);

        Assert.AreEqual(long.MaxValue - 1, cursor);
        Assert.IsEmpty(threads);
    }

    [TestMethod]
    public async Task AReplyAStatusOrAChecklistThatCannotLand_Should_BeRefusedAndChangeNothing()
    {
        var id = await reviewer.Comment(server, "settings", "Something");

        Assert.IsFalse((await client.PostAsJsonAsync($"api/review/{id}/reply", new { text = "  " }, TestContext.CancellationToken)).IsSuccessStatusCode);
        Assert.IsFalse((await client.PostAsJsonAsync($"api/review/{id}/status", new { status = "finished" }, TestContext.CancellationToken)).IsSuccessStatusCode);
        Assert.IsFalse((await client.PostAsJsonAsync("api/review/missing/reply", new { text = "Hi" }, TestContext.CancellationToken)).IsSuccessStatusCode);
        Assert.IsFalse((await client.PostAsJsonAsync("api/review/missing/status", new { status = "done" }, TestContext.CancellationToken)).IsSuccessStatusCode);
        Assert.IsFalse((await client.PutAsJsonAsync("api/review/missing/tasks", new { tasks = Array.Empty<object>() }, TestContext.CancellationToken)).IsSuccessStatusCode);

        var thread = (await server.Agent.GetThreads(TestContext.CancellationToken)).Single(t => t.Id == id);

        Assert.HasCount(1, thread.Messages);
        Assert.AreEqual(WorkbenchReviewStatus.Open, thread.Status);
    }

    [TestMethod]
    public async Task AReplyOrAChecklistWhoseLettersWereLostOnTheWay_Should_BeRefused()
    {
        var id = await reviewer.Comment(server, "settings", "این برچسب درست است؟");

        var reply = await client.PostAsJsonAsync($"api/review/{id}/reply", new { text = "???? ??? ?? ?????? ????.", agent = "Claude Code" }, TestContext.CancellationToken);
        var checklist = await client.PutAsJsonAsync($"api/review/{id}/tasks", new { tasks = new[] { new { text = "????? ???? ?????", done = false } } }, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, reply.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, checklist.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"api/review/{id}/reply", new { text = "بله، با برنامه یکی است.", agent = "Claude Code" }, TestContext.CancellationToken)).StatusCode);

        var thread = await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(reviewer.Session.Threads.Single(t => t.Id == id)), t => t.Messages.Length == 2);

        Assert.AreEqual("بله، با برنامه یکی است.", thread.Messages[1].Text, "Only the reply sent as UTF-8 reaches the reviewer.");
        Assert.IsEmpty(thread.Tasks, "Nor does the checklist whose letters were lost.");
    }

    [TestMethod]
    public async Task APageStatus_Should_BeSetOnlyForAPageTheWorkbenchHas()
    {
        var response = await client.PostAsJsonAsync("api/review/pages/theme/status", new { status = "inreview", agent = "Junie" }, TestContext.CancellationToken);

        Assert.IsTrue(response.IsSuccessStatusCode);

        var page = (await GetReview())["pages"]!.AsArray().Single(p => (string?)p!["page"] == "theme")!;

        Assert.AreEqual(("inreview", "Junie"), ((string?)page["status"], (string?)page["by"]));
        Assert.IsFalse((await client.PostAsJsonAsync("api/review/pages/missing/status", new { status = "approved" }, TestContext.CancellationToken)).IsSuccessStatusCode);
    }

    [TestMethod]
    public async Task AChat_Should_HearOnlyAboutThePagesItListensFor()
    {
        var cursor = CursorOf((await GetReview())["cursor"]!);
        var others = await reviewer.Comment(server, "theme", "For the chat that designs the theme");
        var mine = await reviewer.Comment(server, "assistant", "For the chat that designs the assistant");

        var answer = JsonNode.Parse(await client.GetStringAsync($"api/review/wait?cursor={cursor}&agent=Codex&pages=assistant,settings", TestContext.CancellationToken))!;

        Assert.Contains(mine, CommentsIn(answer));
        Assert.DoesNotContain(others, CommentsIn(answer));

        var listed = CommentsIn(JsonNode.Parse(await client.GetStringAsync("api/review?pages=assistant", TestContext.CancellationToken))!);

        Assert.Contains(mine, listed);
        Assert.DoesNotContain(others, listed);
        Assert.Contains(others, CommentsIn(await GetReview()), "Without pages, every page's comments.");
    }

    private static string[] CommentsIn(JsonNode answer) => [.. answer["comments"]!.AsArray().Select(c => (string)c!["id"]!)];

    // Text on the wire, as a number this long loses its last digits in JavaScript.
    private static long CursorOf(JsonNode cursor) => long.Parse((string)cursor!, CultureInfo.InvariantCulture);
}
