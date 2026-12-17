using Microsoft.Playwright.TestAdapter;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Diagnostics;

/// <summary>
/// The api is reached through a Cloudflare Tunnel, so the client it reports is whatever
/// <c>ForwardedHeaders:KnownIPNetworks</c> lets the connector tell it - the address the rate limiter partitions on and
/// the one <c>UserSession.IP</c> shows a user about their own sessions.
/// <para>
/// Asked over every path, since a plain request, a prerender, a websocket upgrade and /dev-mcp each reach the origin
/// their own way and a forwarding rule right for one can be wrong for another. Each path also has to agree on who is
/// calling: a token that reaches http but not the hub's handshake is the same kind of per-path gap.
/// </para>
/// <para>
/// A prerender and a Blazor Server session call the api from the web app's server, which runs on this machine as the
/// demos do. When that call reaches the api the wrong way, the api reports the server's address, which is this
/// machine's: so the pages are asked from the browser, which runs on another machine when PLAYWRIGHT_SERVER_ENDPOINT
/// says so, and an answer that is this machine's address proves nothing either way.
/// </para>
/// </summary>
[TestClass, Retry(2)]
public partial class ClientIpForwardingTests : AppTestBase
{
    /// <summary>Stops at the closing tag too: the raw prerendered html has no whitespace between the ip and it.</summary>
    private static readonly Regex ClientIpLine = new(@"Client IP:\s*([^\s<]+)", RegexOptions.Compiled);

    /// <summary>With the colon: the device context above the server's sections lists a UserSessionId of its own.</summary>
    private static readonly Regex UserSessionIdLine = new(@"UserSessionId:\s*([0-9a-fA-F-]{36})", RegexOptions.Compiled);

    protected override IAppOpener AppOpener => new WebAppOpener();

    /// <summary>
    /// The ip reported back to the browser, first over http then over the websocket the same page holds open - once
    /// anonymous, once signed in (who the caller is, over each way in, is src/Tests' DiagnosticsAreSafe). The page shows one report at a time, so the assertions run twice against
    /// what is on screen.
    /// <para>
    /// On Blazor Server and on WebAssembly, since each reaches the api another way: Server.Web calls it, and holds the
    /// socket, on the browser's behalf, while WebAssembly calls it from the browser itself.
    /// </para>
    /// <para>
    /// Inconclusive on webkit: under playwright's webkit the page's main thread freezes on /diagnostic before the
    /// report asks the api anything - not even <c>body.innerText</c> can be read - while real Safari answers fine. Open
    /// issue, cause not found yet.
    /// </para>
    /// </summary>
    [TestMethod, TestCategory(TestCategories.Web)]
    [DataRow(false, "Server", DisplayName = "Anonymous, Blazor Server")]
    [DataRow(false, "WebAssembly", DisplayName = "Anonymous, WebAssembly")]
    [DataRow(true, "Server", DisplayName = "Authenticated, Blazor Server")]
    [DataRow(true, "WebAssembly", DisplayName = "Authenticated, WebAssembly")]
    public async Task DiagnosticPage_Should_ReportTheClientsPublicIpAndIdentity_OverHttpAndOverTheSocket(bool signedIn, string renderer)
    {
        if (PlaywrightSettingsProvider.BrowserName is Microsoft.Playwright.BrowserType.Webkit)
            Assert.Inconclusive("Playwright's webkit freezes on /diagnostic, real Safari does not (See the summary).");

        // The session is deleted at cleanup through the database.
        if (signedIn)
            await SkipWithoutGlobalAdminCredentials();

        var page = await OpenApp(App.AdminPanel);

        // The browser's, which is not this machine's when the browser runs on another one.
        var publicIps = await PublicIpProvider.ResolveFromBrowser(page.Context);
        var serverIps = await PublicIpProvider.ResolveThisMachine(TestContext.CancellationToken);

        if (signedIn)
        {
            await WaitUntilInteractive(page);
            await SignIn(page, StoreUser.Email, StoreUser.Password);
        }

        // Blazor Auto starts a load on WebAssembly once the browser holds the WebAssembly app, which it marks with keys
        // starting with blazor-resource-hash, and on the server otherwise. Waited for first in both cases, so a download
        // still under way can't write them back once they are gone.
        await page.WaitForFunctionAsync("() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash'))", null,
                                        new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });
        if (renderer is "Server")
        {
            await page.EvaluateAsync("() => Object.keys(localStorage).filter(k => k.startsWith('blazor-resource-hash')).forEach(k => localStorage.removeItem(k))");
        }

        // A full load, so both the http client and the hub's handshake start from the stored token.
        await page.GotoAsync(new Uri(new Uri(DeployedApps.AdminPanel), "diagnostic").ToString());

        var report = page.Locator(".report");
        var patience = new LocatorAssertionsToContainTextOptions { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds };

        // The server compiles code at run time, and WebAssembly interprets it or was compiled ahead of time.
        await page.WaitForBlazorInteractive();
        await Expect(page.Locator(".pairs .key:text-is('IsDynamicCodeCompiled') + .value"))
            .ToHaveTextAsync(renderer is "Server" ? "True" : "False", new() { Timeout = patience.Timeout });

        // The page runs itself over http on load. Matched by name, so the second half can't pass on the first's answer.
        await Expect(report).ToContainTextAsync("Via: Http", patience);
        var httpIp = await AssertPublicIp(report, publicIps, serverIps);

        await page.GetByRole(AriaRole.Button, new() { Name = "Ask over SignalR" }).ClickAsync();

        await Expect(report).ToContainTextAsync("Via: SignalR", patience);
        var signalRIp = await AssertPublicIp(report, publicIps, serverIps);

        AssertTellsTheBrowserFromTheServer([httpIp, signalRIp], serverIps);
    }

    private async Task<string> AssertPublicIp(ILocator report, IReadOnlyCollection<string> publicIps, IReadOnlyCollection<string> serverIps)
    {
        var rendered = await report.InnerTextAsync();

        return AssertBrowsersIp(ReadClientIps(rendered).Single(), publicIps, serverIps, $"Report:{Environment.NewLine}{rendered}");
    }

    private static string AssertBrowsersIp(string reportedIp, IReadOnlyCollection<string> publicIps, IReadOnlyCollection<string> serverIps, string source)
    {
        Assert.Contains(reportedIp, publicIps,
            $"The api reported '{reportedIp}' as the browser's ip, which is none of [{string.Join(", ", publicIps)}]{(serverIps.Contains(reportedIp) ? ", but is the server's own" : "")}. {source}");

        return reportedIp;
    }

    /// <summary>
    /// Called once the test's other checks passed. An ip that is the browser's and the server's as well, such as the
    /// address a network's machines share behind NAT, can't tell a forwarded ip from the server's own.
    /// </summary>
    private static void AssertTellsTheBrowserFromTheServer(IEnumerable<string> reportedIps, IReadOnlyCollection<string> serverIps)
    {
        var sharedIps = reportedIps.Where(serverIps.Contains).Distinct().ToArray();

        if (sharedIps.Length > 0)
            Assert.Inconclusive($"The api reported '{string.Join("', '", sharedIps)}', the browser's ip and the server's as well, so it can't tell the two apart. Run the browser on a machine with an address of its own (PLAYWRIGHT_SERVER_ENDPOINT).");
    }

    /// <summary>
    /// The page's document alone, as the browser receives it, so only the server-side render runs - where the ip travels
    /// furthest. Todo's web app calls a separate api, Sales' api is part of the same app, so the two rows cover a hop that
    /// exists and one that does not. Nothing to sign in with here, so only the anonymous half.
    /// </summary>
    [TestMethod, TestCategory(TestCategories.Web)]
    [DataRow(App.Todo, DisplayName = "Todo (standalone API)")]
    [DataRow(App.Sales, DisplayName = "Sales (integrated API)")]
    public async Task PrerenderedDiagnosticPage_Should_ReportTheClientsPublicIp_AndAnAnonymousCaller(App app)
    {
        var publicIps = await PublicIpProvider.ResolveFromBrowser(Context);
        var serverIps = await PublicIpProvider.ResolveThisMachine(TestContext.CancellationToken);

        // No script or style: the app never starts, so nothing but the render asks the api.
        await Page.RouteAsync("**/*", route => route.Request.IsNavigationRequest ? route.ContinueAsync() : route.AbortAsync());

        var response = await Page.GotoAsync(new Uri(new Uri(DeployedApps.AddressOf(app)), "diagnostic").ToString(),
                                            new() { WaitUntil = WaitUntilState.Commit, Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });

        var html = await response!.TextAsync();

        Assert.Contains("Client IP:", html, $"{app}'s prerendered html carries no diagnostic report, so the page never ran server-side.");

        var decoded = WebUtility.HtmlDecode(html);

        var reportedIp = AssertBrowsersIp(ReadClientIps(decoded).First(), publicIps, serverIps, $"It came from {app}'s prerender.");

        AssertCaller(decoded, signedIn: false, sessionId: null);

        AssertTellsTheBrowserFromTheServer([reportedIp], serverIps);
    }

    /// <summary>
    /// A WebAssembly page sends some of its calls, such as the session's update and the sign-out, to its own origin's
    /// <c>/api</c>, which Server.Web forwards to the api. Asked by loading that address, so the request leaves from the
    /// browser. Sales' api is part of its web app, so there is nothing in between to ask.
    /// </summary>
    [TestMethod, TestCategory(TestCategories.Web)]
    [DataRow(App.AdminPanel, DisplayName = "AdminPanel")]
    [DataRow(App.Todo, DisplayName = "Todo")]
    public async Task ApiCallsTheWebAppForwards_Should_ReportTheClientsPublicIp(App app)
    {
        var publicIps = await PublicIpProvider.ResolveFromBrowser(Context);
        var serverIps = await PublicIpProvider.ResolveThisMachine(TestContext.CancellationToken);

        var response = await Page.GotoAsync(new Uri(new Uri(DeployedApps.AddressOf(app)), "api/v1/Diagnostic/PerformDiagnostic").ToString(),
                                            new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });

        Assert.IsTrue(response!.Ok, $"{app}'s web app answered its own /api with {response.Status}.");

        var report = string.Join(Environment.NewLine, System.Text.Json.JsonSerializer.Deserialize<string[]>(await response.TextAsync())!);

        var reportedIp = AssertBrowsersIp(ReadClientIps(report).Single(), publicIps, serverIps, $"It came through {app}'s web app. Report:{Environment.NewLine}{report}");

        AssertTellsTheBrowserFromTheServer([reportedIp], serverIps);
    }

    /// <summary>
    /// The same question over <c>/dev-mcp</c>, from this process rather than a browser. Authenticated only: the endpoint
    /// authorizes nobody else.
    /// </summary>
    [TestMethod, TestCategory(TestCategories.Api)]
    public async Task DevMcp_Should_ReportTheClientsPublicIp_AndItsAuthenticatedSession()
    {
        var publicIps = await PublicIpProvider.Resolve(TestContext.CancellationToken);

        var mcp = (await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken)).McpClient!;

        var report = await mcp.GetDiagnosticReport(TestContext.CancellationToken);

        Assert.Contains("Via: DevMcp", report,
            $"GetDiagnosticReport answered without saying which path it came in on, so this deployment predates it. Report:{Environment.NewLine}{report}");

        var reportedIp = ReadClientIps(report).First();

        Assert.Contains(reportedIp, publicIps,
            $"The dev mcp reported '{reportedIp}' as this caller's ip, which is none of [{string.Join(", ", publicIps)}]. Report:{Environment.NewLine}{report}");

        AssertCaller(report, signedIn: true, sessionId: null);
    }

    /// <summary>
    /// <paramref name="serverReport"/> says whether the call was authenticated, and names a session exactly when it
    /// was - <paramref name="sessionId"/> when the test knows which one.
    /// </summary>
    private static void AssertCaller(string serverReport, bool signedIn, Guid? sessionId)
    {
        Assert.Contains($"IsAuthenticated: {signedIn.ToString().ToLowerInvariant()}", serverReport,
            $"The report does not say the call was {(signedIn ? "authenticated" : "anonymous")}. Report:{Environment.NewLine}{serverReport}");

        var reportedSessionIds = UserSessionIdLine.Matches(serverReport).Select(match => Guid.Parse(match.Groups[1].Value)).ToArray();

        if (signedIn is false)
        {
            Assert.IsEmpty(reportedSessionIds, $"An anonymous call was reported with a user session. Report:{Environment.NewLine}{serverReport}");
            return;
        }

        Assert.HasCount(1, reportedSessionIds, $"An authenticated call has to name exactly one user session. Report:{Environment.NewLine}{serverReport}");

        if (sessionId is not null)
        {
            Assert.AreEqual(sessionId.Value, reportedSessionIds[0], "The report names a session other than the one this page signed in with.");
        }
    }

    /// <summary>Every ip the report names, one per path it was asked over.</summary>
    private static string[] ReadClientIps(string report)
    {
        var matches = ClientIpLine.Matches(report);

        Assert.IsNotEmpty(matches, $"No 'Client IP' line in:{Environment.NewLine}{report}");

        return [.. matches.Select(match => PublicIpProvider.Normalize(match.Groups[1].Value))];
    }
}
