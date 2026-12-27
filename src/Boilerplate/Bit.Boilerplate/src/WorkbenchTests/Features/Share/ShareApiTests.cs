using Bit.Bcrdt;
using Microsoft.Extensions.DependencyInjection;

namespace Boilerplate.WorkbenchTests.Features.Share;

/// <summary>
/// The Workbench's public link, the way the Share button and an agent use it: the user asks from a session through the
/// relay, as from a browser, and the agent finds the request in its waits and answers over HTTP. Not in parallel: the
/// document holds one link at a time.
/// </summary>
[TestClass, TestCategory("IntegrationTest"), DoNotParallelize]
public class ShareApiTests
{
    private const string Address = "http://localhost:6241";

    public TestContext TestContext { get; set; } = default!;

    private WorkbenchTestServer server = default!;
    private HttpClient client = default!;
    private WorkbenchTestReviewer user = default!;

    [TestInitialize]
    public async Task Initialize()
    {
        server = await WorkbenchTestsInitializer.SharedServer;
        client = server.CreateClient();

        if (await server.Agent.GetShare(TestContext.CancellationToken) is { } left)
        {
            await server.Agent.RemoveShare(left.Id, TestContext.CancellationToken);
        }

        user = await WorkbenchTestReviewer.Open(server, name: "Sarah");
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        client.Dispose();
        await user.DisposeAsync();
    }

    /// <summary>Has an agent call, then asks for a link the way the Share button does, once the user's session sees the agent.</summary>
    private async Task<WorkbenchShareLink> Ask(params string[] allowedMail)
    {
        await server.Agent.Wait("Codex", long.MaxValue, TimeSpan.Zero, TestContext.CancellationToken);
        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(user.Session.IsAgentConnected && user.Session.ShareLink is null), ready => ready);

        Assert.IsTrue(await user.Change(session => Task.FromResult(session.RequestShare(Address, allowedMail.Length > 0 ? allowedMail : ["*@example.com"], "Sarah"))));

        return (await WorkbenchTestReviewer.WaitFor(() => server.Agent.GetShare(TestContext.CancellationToken), share => share is { Status: WorkbenchShareStatus.Requested }))!;
    }

    /// <summary>The user's copy of the link, once the relay has brought it there.</summary>
    private Task<WorkbenchShareLink?> Seen(Func<WorkbenchShareLink?, bool> condition) => WorkbenchTestReviewer.WaitFor(() => Task.FromResult(user.Session.ShareLink), condition);

    private Task<HttpResponseMessage> Claim(string id, string agent) => client.PostAsJsonAsync($"api/share/{id}/claim", new { agent }, TestContext.CancellationToken);

    private Task<HttpResponseMessage> Send(string id, object body) => client.PostAsJsonAsync($"api/share/{id}", body, TestContext.CancellationToken);

    [TestMethod]
    public async Task ARequest_Should_ReachTheAgentWhateverPagesItListensFor()
    {
        var link = await Ask("Alice@Example.com", "*@contoso.com");

        var review = JsonNode.Parse(await client.GetStringAsync("api/review/wait?cursor=0&agent=Codex&pages=no-such-page", TestContext.CancellationToken))!;
        var share = review["share"]!;

        Assert.AreEqual(link.Id, (string?)share["id"]);
        Assert.AreEqual("start", (string?)share["request"]);
        Assert.AreEqual(Address, (string?)share["address"]);
        Assert.AreSequenceEqual(new[] { "alice@example.com", "*@contoso.com" }, share["allowedMail"]!.AsArray().Select(m => (string?)m).ToArray());
        Assert.IsGreaterThanOrEqualTo(link.Sequence, CursorOf(review["cursor"]!), "The cursor moves past the request, so the next wait doesn't bring it again.");

        var listed = JsonNode.Parse(await client.GetStringAsync("api/review?pages=no-such-page", TestContext.CancellationToken))!["share"];

        Assert.IsNotNull(listed);
        Assert.AreEqual(link.Id, (string?)listed["id"]);
    }

    [TestMethod]
    public async Task ARequestMadeAsSoonAsTheButtonAllowsIt_Should_ReachTheAgent()
    {
        // The highest client id wins over whatever is written without knowing what it wrote, as a circuit's copy would before it has caught up.
        using var earlier = new BcrdtDocument(new BcrdtDocumentOptions { ClientId = ulong.MaxValue });
        earlier.Transact(_ =>
        {
            Assert.IsTrue(WorkbenchShareDocument.Request(earlier.GetMap(WorkbenchShareDocument.MapName), "earlier", Address, ["*@example.com"], "Sarah"));
            Assert.IsTrue(WorkbenchShareDocument.Remove(earlier.GetMap(WorkbenchShareDocument.MapName), "earlier"));
        });
        await server.ReviewHost.EditAsync(WorkbenchReviewDocument.Id, document => document.ApplyUpdate(earlier.EncodeStateAsUpdate()));
        await server.Agent.Wait("Codex", long.MaxValue, TimeSpan.Zero, TestContext.CancellationToken);

        await using var reopened = await WorkbenchTestReviewer.Open(server, name: "Sarah");
        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(reopened.Session.IsAgentConnected), connected => connected);

        Assert.IsTrue(await reopened.Change(session => Task.FromResult(session.RequestShare(Address, ["*@example.com"], "Sarah"))));
        await WorkbenchTestReviewer.WaitFor(() => server.Agent.GetShare(TestContext.CancellationToken), share => share is { Status: WorkbenchShareStatus.Requested });
    }

    [TestMethod]
    public async Task ARequest_Should_ReachAnAgentWaitingOnItsProgressTask()
    {
        var created = await client.PostAsJsonAsync("api/progress", new { title = "Deploy", agent = "Claude Code" }, TestContext.CancellationToken);
        var taskId = (string)JsonNode.Parse(await created.Content.ReadAsStringAsync(TestContext.CancellationToken))!["id"]!;

        try
        {
            var link = await Ask();
            var wait = JsonNode.Parse(await client.GetStringAsync($"api/progress/{taskId}/wait?cursor=0&agent=Claude%20Code", TestContext.CancellationToken))!;

            Assert.IsNotNull(wait["share"]);
            Assert.AreEqual(link.Id, (string?)wait["share"]!["id"]);
            Assert.IsGreaterThanOrEqualTo(link.Sequence, CursorOf(wait["cursor"]!));
        }
        finally
        {
            await server.Services.GetRequiredService<WorkbenchProgressAgent>().Delete(taskId, CancellationToken.None);
        }
    }

    [TestMethod]
    public async Task TheFirstAgentToTakeIt_Should_MakeTheLink()
    {
        var link = await Ask();

        Assert.AreEqual(HttpStatusCode.NoContent, (await Claim(link.Id, "Claude Code")).StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, (await Claim(link.Id, "Codex")).StatusCode, "Another chat doesn't start a second bit share.");
        Assert.AreEqual("Claude Code", (await Seen(s => s is { Status: WorkbenchShareStatus.Preparing }))!.Agent);

        var review = JsonNode.Parse(await client.GetStringAsync("api/review", TestContext.CancellationToken))!;
        var since = CursorOf(review["cursor"]!);

        Assert.IsNull(review["share"], "A request an agent took waits for nobody.");

        Assert.AreEqual(HttpStatusCode.Conflict, (await Send(link.Id, new { agent = "Codex", url = "https://other-river.trycloudflare.com" })).StatusCode, "Only the chat that took it answers it.");
        Assert.AreEqual(HttpStatusCode.NoContent, (await Send(link.Id, new { agent = "Claude Code", url = "https://calm-river.trycloudflare.com" })).StatusCode);

        var ready = (await Seen(s => s is { Status: WorkbenchShareStatus.Ready }))!;

        Assert.AreEqual("https://calm-river.trycloudflare.com", ready.Url);
        Assert.IsTrue(ready.IsLive);
        Assert.IsFalse(await user.Change(session => Task.FromResult(session.RequestShare(Address, ["*@example.com"], "Sarah"))), "A live link is shown again, not asked for twice.");

        var (_, _, share) = await server.Agent.Wait("Codex", since, TimeSpan.FromMilliseconds(300), TestContext.CancellationToken);
        Assert.IsNull(share);
    }

    [TestMethod]
    [DataRow("{\"agent\":\"Codex\",\"url\":\"http://calm-river.trycloudflare.com\"}")]
    [DataRow("{\"agent\":\"Codex\",\"url\":\"calm-river.trycloudflare.com\"}")]
    [DataRow("{\"agent\":\"Codex\"}")]
    public async Task TheLink_Should_BeAnHttpsAddressOrAReason(string body)
    {
        var link = await Ask();

        await Claim(link.Id, "Codex");

        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsync($"api/share/{link.Id}", content, TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    public async Task AFailure_Should_ReachTheUserAndLetThemTryAgain()
    {
        var link = await Ask();

        await Claim(link.Id, "Codex");
        Assert.AreEqual(HttpStatusCode.NoContent, (await Send(link.Id, new { agent = "Codex", error = "cloudflared exited with 1" })).StatusCode);

        Assert.AreEqual("cloudflared exited with 1", (await Seen(s => s is { Status: WorkbenchShareStatus.Failed }))!.Error);
        Assert.IsTrue(await user.Change(session => Task.FromResult(session.RequestShare(Address, ["*@example.com"], "Sarah"))));
    }

    [TestMethod]
    public async Task StopSharing_Should_AskTheAgentThatMadeItToStopIt()
    {
        var link = await Ask();

        await Claim(link.Id, "Claude Code");
        await Send(link.Id, new { agent = "Claude Code", url = "https://calm-river.trycloudflare.com" });
        await Seen(s => s is { Status: WorkbenchShareStatus.Ready });

        var since = CursorOf(JsonNode.Parse(await client.GetStringAsync("api/review", TestContext.CancellationToken))!["cursor"]!);
        var waiting = client.GetStringAsync($"api/review/wait?cursor={since}&agent=Claude%20Code", TestContext.CancellationToken);

        await user.Change(session => session.StopShare());

        var share = JsonNode.Parse(await waiting.WaitAsync(TimeSpan.FromSeconds(20), TestContext.CancellationToken))!["share"]!;

        Assert.AreEqual((link.Id, "stop", "Claude Code"), ((string?)share["id"], (string?)share["request"], (string?)share["agent"]), "Only the chat that took this id has a bit share to stop.");
        Assert.AreEqual(HttpStatusCode.Conflict, (await Send(link.Id, new { agent = "Claude Code", url = "https://calm-river.trycloudflare.com" })).StatusCode, "A link the user stopped isn't shown again.");
        Assert.IsFalse(await user.Change(session => Task.FromResult(session.RequestShare(Address, ["*@example.com"], "Sarah"))), "A new link waits until the agent stopped this one.");

        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync($"api/share/{link.Id}", TestContext.CancellationToken)).StatusCode);
        await Seen(s => s is null);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.DeleteAsync($"api/share/{link.Id}", TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    public async Task AnOldRequest_Should_BeNoAgentsToTake()
    {
        var link = await Ask();

        await server.ReviewHost.EditAsync(WorkbenchReviewDocument.Id, document =>
            document.GetMap(WorkbenchShareDocument.MapName).Set("requestedAt", (DateTimeOffset.UtcNow - WorkbenchShareLink.RequestFor - TimeSpan.FromMinutes(1)).ToString("O", CultureInfo.InvariantCulture)));

        Assert.IsNull(JsonNode.Parse(await client.GetStringAsync("api/review/wait?cursor=0&agent=Codex", TestContext.CancellationToken))!["share"], "The user may have left, and the address may serve something else by now.");
        Assert.AreEqual(HttpStatusCode.Conflict, (await Claim(link.Id, "Codex")).StatusCode);

        await Seen(s => s is { IsExpired: true });
        Assert.IsTrue(await user.Change(session => Task.FromResult(session.RequestShare(Address, ["*@example.com"], "Sarah"))), "The user asks again.");
    }

    [TestMethod]
    public async Task ARequestNoAgentTook_Should_BeDroppedOnCancel()
    {
        await Ask();

        await user.Change(session => session.StopShare());

        Assert.IsNull(await WorkbenchTestReviewer.WaitFor(() => server.Agent.GetShare(TestContext.CancellationToken), share => share is null));
    }

    [TestMethod]
    public async Task OnlyThisComputer_Should_AskForALink()
    {
        await server.Agent.Wait("Codex", long.MaxValue, TimeSpan.Zero, TestContext.CancellationToken);

        await using var visitor = await WorkbenchTestReviewer.Open(server, isLocal: false, name: "Visitor");
        await using var invited = await WorkbenchTestReviewer.Open(server, isLocal: false, name: "Phone", isInvited: true);

        Assert.IsFalse(visitor.Session.IsOnThisMachine);
        Assert.IsFalse(await visitor.Change(session => Task.FromResult(session.RequestShare(Address, ["*@example.com"], "Visitor"))));
        Assert.IsFalse(await invited.Change(session => Task.FromResult(session.RequestShare(Address, ["*@example.com"], "Phone"))), "An invite lets a reviewer comment, not open the Workbench to others.");
        Assert.IsNull(await server.Agent.GetShare(TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow("alice@example.com", "alice@example.com")]
    [DataRow(" Alice@Example.com, *@contoso.com;bob@example.org\nalice@example.com ", "alice@example.com|*@contoso.com|bob@example.org")]
    [DataRow("alice@example.com\u060C bob@example.org\u060C*@contoso.com", "alice@example.com|bob@example.org|*@contoso.com")]
    public void AllowedMail_Should_BeReadFromWhatTheUserWrote(string text, string expected)
    {
        Assert.AreSequenceEqual(expected.Split('|'), WorkbenchShareDocument.ParseAllowedMail(text)!.ToArray());
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("alice")]
    [DataRow("*@")]
    [DataRow("alice@example")]
    [DataRow("al*ce@example.com")]
    [DataRow("alice@example.com, bob")]
    public void AllowedMail_Should_RefuseWhatBitShareWouldRefuse(string text)
    {
        Assert.IsNull(WorkbenchShareDocument.ParseAllowedMail(text));
    }

    // Text on the wire, as a number this long loses its last digits in JavaScript.
    private static long CursorOf(JsonNode cursor) => long.Parse((string)cursor!, CultureInfo.InvariantCulture);
}
