using System.Net.Sockets;
using System.Net.WebSockets;
using Bit.Bcrdt;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;

namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// Only this machine can talk to the agent: the agent's endpoints answer only local requests, a review opened from
/// anywhere else is read-only, and the document's relay takes only the Workbench's own connections.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class ReviewAccessTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("GET", "api/review")]
    [DataRow("GET", "api/review/wait?cursor=0")]
    [DataRow("POST", "api/review/abc/reply")]
    [DataRow("POST", "api/review/abc/status")]
    [DataRow("PUT", "api/review/abc/tasks")]
    [DataRow("GET", "api/review/abc/screenshot")]
    [DataRow("POST", "api/review/pages/theme/status")]
    [DataRow("GET", "api/review/invite")]
    [DataRow("POST", "api/share/abc/claim")]
    [DataRow("POST", "api/share/abc")]
    [DataRow("DELETE", "api/share/abc")]
    public async Task TheAgentsEndpoints_Should_NotExistForARemoteRequest(string method, string url)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();

        using var throughTunnel = WorkbenchTestServer.Remote(new(method), url, method is "GET" ? null : new { text = "hi", status = "done" });
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.SendAsync(throughTunnel, TestContext.CancellationToken)).StatusCode);

        using var publicHost = new HttpRequestMessage(new(method), url);
        publicHost.Headers.Host = "workbench.example.com";
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.SendAsync(publicHost, TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("pages/buildings")]
    [DataRow("preview/buildings")]
    [DataRow("boards")]
    public async Task ThePages_Should_StillOpenForARemoteRequest(string url)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();

        using var request = WorkbenchTestServer.Remote(HttpMethod.Get, url);

        Assert.AreEqual(HttpStatusCode.OK, (await client.SendAsync(request, TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    public async Task ARemoteReviewer_Should_ReadTheReviewButChangeNothing()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;

        await using var local = await WorkbenchTestReviewer.Open(server);
        await using var remote = await WorkbenchTestReviewer.Open(server, isLocal: false, name: "Visitor");

        Assert.IsTrue(local.Session.CanWrite);
        Assert.IsFalse(remote.Session.CanWrite);

        var id = await local.Comment(server, "assistant", "Seen from afar");

        var seen = await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(remote.Session.Threads.FirstOrDefault(t => t.Id == id)), t => t is not null);

        Assert.AreEqual("Seen from afar", seen!.Messages[0].Text);

        var own = await remote.AddComment("assistant", "Only in my tab");

        Assert.IsNotNull(own);
        Assert.Contains(t => t.Id == own, remote.Session.Threads);
        Assert.IsTrue(remote.Session.CanChange(own));
        Assert.IsFalse(remote.Session.CanChange(id));

        remote.Session.Reply(id, "Visitor", "Me too");
        remote.Session.SetStatus(id, WorkbenchReviewStatus.Done);
        remote.Session.SetPageStatus("assistant", WorkbenchPageStatus.Built, "Visitor");
        remote.Session.Delete(id);

        await local.Change(session => session.Reply(id, "Reviewer", "A marker after the visitor's attempts"));

        var thread = await WorkbenchTestReviewer.WaitFor(() => server.Agent.GetThreads(TestContext.CancellationToken), threads => threads.Single(t => t.Id == id).Messages.Length == 2);
        var result = thread.Single(t => t.Id == id);

        Assert.AreEqual(WorkbenchReviewStatus.Open, result.Status);
        Assert.DoesNotContain(m => m.Author == "Visitor", result.Messages);
        Assert.DoesNotContain(t => t.Id == own, thread);

        var pages = await server.Agent.GetPages(TestContext.CancellationToken);

        Assert.AreNotEqual<WorkbenchPageStatus?>(WorkbenchPageStatus.Built, pages.TryGetValue("assistant", out var page) ? page.Status : null);
    }

    [TestMethod]
    public async Task TheRelay_Should_RefuseAConnectionWithoutTheWorkbenchsSecret()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        var address = new UriBuilder(server.Address) { Scheme = "ws", Path = $"ws/review/{WorkbenchReviewDocument.Id}" }.Uri;

        using (var stranger = new ClientWebSocket())
        {
            await AssertRefused(stranger, address);
        }

        using (var guesser = new ClientWebSocket())
        {
            guesser.Options.SetRequestHeader(WorkbenchReviewRelay.SecretHeader, new string('0', 64));
            await AssertRefused(guesser, address);
        }

        using (var otherDocument = new ClientWebSocket())
        {
            otherDocument.Options.SetRequestHeader(WorkbenchReviewRelay.SecretHeader, WorkbenchReviewRelay.Secret);
            await AssertRefused(otherDocument, new UriBuilder(address) { Path = "ws/review/another-document" }.Uri);
        }

        using var workbench = new ClientWebSocket();

        workbench.Options.SetRequestHeader(WorkbenchReviewRelay.SecretHeader, WorkbenchReviewRelay.Secret);
        await workbench.ConnectAsync(address, TestContext.CancellationToken);

        Assert.AreEqual(WebSocketState.Open, workbench.State);
    }

    /// <summary>
    /// IIS, running the Workbench out of process, answers 400 to a request to the Workbench's own port that lacks the token it
    /// pairs its requests with, and the relay's requests go to that port.
    /// </summary>
    [TestMethod]
    public async Task TheRelay_Should_CarryIisPairingToken()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        var addresses = new ServerAddressesFeature();
        addresses.Addresses.Add($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}");
        var features = new FeatureCollection();
        features.Set<IServerAddressesFeature>(addresses);
        var server = A.Fake<IServer>();
        A.CallTo(() => server.Features).Returns(features);

        await using var services = new ServiceCollection()
            .AddSingleton(server)
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection([new("TOKEN", "pairing-token")]).Build())
            .AddSingleton<WorkbenchReviewRelay>()
            .BuildServiceProvider();

        await using var transport = services.GetRequiredService<WorkbenchReviewRelay>().Create(WorkbenchReviewDocument.Id);
        var connecting = transport.ConnectAsync(TestContext.CancellationToken).AsTask();

        var request = new List<string>();
        using (var iis = await listener.AcceptTcpClientAsync(TestContext.CancellationToken))
        using (var reader = new StreamReader(iis.GetStream()))
        {
            for (var line = await reader.ReadLineAsync(TestContext.CancellationToken); string.IsNullOrEmpty(line) is false; line = await reader.ReadLineAsync(TestContext.CancellationToken))
            {
                request.Add(line);
            }
        }

        await Assert.ThrowsAsync<Exception>(() => connecting);
        Assert.Contains($"{WorkbenchReviewRelay.IisPairingTokenHeader}: pairing-token", request);
    }

    private async Task AssertRefused(ClientWebSocket socket, Uri address)
    {
        await socket.ConnectAsync(address, TestContext.CancellationToken);

        var buffer = new byte[4096];
        var refusal = await socket.ReceiveAsync(buffer, TestContext.CancellationToken);
        var message = BcrdtSyncProtocol.Decode(buffer.AsMemory(0, refusal.Count));

        Assert.AreEqual(BcrdtSyncMessageKind.Auth, message.Kind);
        Assert.IsFalse(BcrdtSyncProtocol.DecodeAuth(message.Payload).Permitted);

        var close = await socket.ReceiveAsync(buffer, TestContext.CancellationToken);

        Assert.AreEqual(WebSocketMessageType.Close, close.MessageType);
        Assert.AreEqual(WebSocketCloseStatus.PolicyViolation, close.CloseStatus);
    }
}
