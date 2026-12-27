using Microsoft.Extensions.DependencyInjection;

namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// A browser on this computer also opens other sites, and their pages can send requests to a local address: such a request is a
/// visitor's, never this computer's. Every browser names the page's origin on a WebSocket's handshake and on a request that
/// changes something; Chromium adds Sec-Fetch-Site to all its requests but a WebSocket's.
/// </summary>
[TestClass]
public class WorkbenchOtherSitesTests
{
    public TestContext TestContext { get; set; } = default!;

    private static HttpContext Request(params (string Name, string Value)[] headers)
    {
        var context = WorkbenchTestReviewer.CreateHttpContext(new("http://localhost:6030/"), isLocal: true);

        foreach (var (name, value) in headers)
        {
            context.Request.Headers[name] = value;
        }

        return context;
    }

    [TestMethod, TestCategory("UnitTest")]
    [DataRow("https://example.com")]
    [DataRow("http://localhost:6031")]
    [DataRow("http://127.0.0.1:6030")]
    [DataRow("null")] // A page in a sandboxed frame
    public void ARequestOfAnotherOriginsPage_Should_NotBeLocal(string origin)
    {
        Assert.IsFalse(WorkbenchLocalRequests.IsLocal(Request(("Origin", origin))));
    }

    [TestMethod, TestCategory("UnitTest")]
    public void ARequestAnotherSitesPageLoads_Should_NotBeLocal()
    {
        Assert.IsFalse(WorkbenchLocalRequests.IsLocal(Request(("Sec-Fetch-Site", "cross-site"))));
        Assert.IsFalse(WorkbenchLocalRequests.IsLocal(Request(("Sec-Fetch-Site", "cross-site"), ("Sec-Fetch-Mode", "no-cors"))));
    }

    [TestMethod, TestCategory("UnitTest")]
    public void TheWorkbenchsOwnPagesAndALinkTheUserFollows_Should_BeLocal()
    {
        Assert.IsTrue(WorkbenchLocalRequests.IsLocal(Request(("Origin", "http://localhost:6030"))));
        Assert.IsTrue(WorkbenchLocalRequests.IsLocal(Request(("Origin", "http://localhost:6030"), ("Sec-Fetch-Site", "same-origin"), ("Sec-Fetch-Mode", "cors"))));
        Assert.IsTrue(WorkbenchLocalRequests.IsLocal(Request(("Sec-Fetch-Site", "none"), ("Sec-Fetch-Mode", "navigate"))));
        Assert.IsTrue(WorkbenchLocalRequests.IsLocal(Request(("Sec-Fetch-Site", "cross-site"), ("Sec-Fetch-Mode", "navigate"))), "A task's link in a chat or a pull request opens as this computer's.");
    }

    [TestMethod, TestCategory("IntegrationTest")]
    [DataRow("GET", "api/progress")]
    [DataRow("GET", "api/review")]
    [DataRow("GET", "api/workbench")]
    [DataRow("POST", "api/progress")]
    public async Task TheAgentsEndpoints_Should_NotExistForAnotherSitesPage(string method, string url)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();

        using var request = new HttpRequestMessage(new(method), url) { Content = method is "GET" ? null : JsonContent.Create(new { title = "From another site" }) };
        request.Headers.Add("Origin", "https://example.com");
        request.Headers.Add("Sec-Fetch-Site", "cross-site");
        request.Headers.Add("Sec-Fetch-Mode", "cors");

        Assert.AreEqual(HttpStatusCode.NotFound, (await client.SendAsync(request, TestContext.CancellationToken)).StatusCode);
    }

    /// <summary>A circuit takes its rights from its WebSocket's handshake, which in Chromium carries the origin alone.</summary>
    [TestMethod, TestCategory("IntegrationTest")]
    [DataRow("https://example.com", false)]
    [DataRow("null", false)]
    [DataRow(null, true)]
    public async Task ACircuit_Should_HaveThisComputersRightsOnlyFromTheWorkbenchsOwnPage(string? origin, bool isLocal)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        var handshake = WorkbenchTestReviewer.CreateHttpContext(server.Address, isLocal: true);

        handshake.Request.Path = "/_blazor";
        handshake.Request.Headers.Origin = origin ?? server.Address.GetLeftPart(UriPartial.Authority);

        await using var scope = server.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = handshake;
        var session = scope.ServiceProvider.GetRequiredService<WorkbenchReviewSession>();

        Assert.AreEqual((isLocal, isLocal, isLocal, isLocal), (session.CanWrite, session.IsOnThisMachine, session.SavesComments, session.CanSeeTasks));
    }
}
