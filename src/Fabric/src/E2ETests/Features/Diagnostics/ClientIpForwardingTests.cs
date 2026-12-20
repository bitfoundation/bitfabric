using Microsoft.Playwright.TestAdapter;

namespace Bit.Fabric.E2ETests.Features.Diagnostics;

/// <summary>
/// The api is reached through a Cloudflare Tunnel, so the client it reports is whatever
/// <c>ForwardedHeaders:KnownIPNetworks</c> lets the connector tell it - the address the rate limiter partitions on and
/// the one a user's sessions list shows. Asked over every path, since a plain request, a prerender, a websocket upgrade
/// and <c>/dev-mcp</c> each reach the api their own way, and a forwarding rule right for one can be wrong for another.
/// A prerender calls the api from the web app's server, so an api that trusts the wrong hop reports that server's address
/// instead of the browser's.
/// </summary>
[TestClass, Retry(2)]
public partial class ClientIpForwardingTests : AppTestBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    /// <summary>
    /// The address reported back to the browser, first over http then over the websocket the same page holds open, once
    /// anonymous and once signed in. Inconclusive on webkit: Playwright's webkit freezes on /diagnostic before the report
    /// asks the api anything, while real Safari answers.
    /// </summary>
    [TestMethod, TestCategory(TestCategories.Web)]
    [DataRow(false, DisplayName = "Anonymous")]
    [DataRow(true, DisplayName = "Signed in")]
    public async Task DiagnosticPage_Should_ReportTheBrowsersPublicIpAndIdentity_OverHttpAndOverTheSocket(bool signedIn)
    {
        if (PlaywrightSettingsProvider.BrowserName is Microsoft.Playwright.BrowserType.Webkit)
            Assert.Inconclusive("Playwright's webkit freezes on /diagnostic, real Safari does not (See the summary).");

        var member = signedIn ? await TestSiteAccounts.Member() : null;

        var page = await OpenApp();

        var publicIps = await PublicIpProvider.ResolveFromBrowser(page.Context);

        if (member is not null)
        {
            await WaitUntilInteractive(page);
            await SignIn(page, member);
        }

        // A full load, so both the http client and the hub's handshake start from the stored token.
        await page.GotoAsync(TestSite.Page(PageUrls.Diagnostic).ToString());

        // The prerendered page shows a report too, and its button does nothing until the app takes it over.
        await WaitUntilInteractive(page);

        var report = page.Locator(".report");
        var patience = new LocatorAssertionsToContainTextOptions { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds };

        await Expect(report).ToContainTextAsync("Via: Http", patience);
        AssertReport(await report.InnerTextAsync(), publicIps, signedIn);

        await page.GetByRole(AriaRole.Button, new() { Name = "Ask over SignalR" }).ClickAsync();

        await Expect(report).ToContainTextAsync("Via: SignalR", patience);
        AssertReport(await report.InnerTextAsync(), publicIps, signedIn);
    }

    /// <summary>The page's document alone, so nothing but the server-side render asks the api.</summary>
    [TestMethod, TestCategory(TestCategories.Web), TestCategory(TestCategories.ReadOnly)]
    public async Task PrerenderedDiagnosticPage_Should_ReportTheBrowsersPublicIp_AndAnAnonymousCaller()
    {
        var publicIps = await PublicIpProvider.ResolveFromBrowser(Context);

        await Page.RouteAsync("**/*", route => route.Request.IsNavigationRequest ? route.ContinueAsync() : route.AbortAsync());

        var response = await Page.GotoAsync(TestSite.Page(PageUrls.Diagnostic).ToString(),
                                            new() { WaitUntil = WaitUntilState.Commit, Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });

        var html = WebUtility.HtmlDecode(await response!.TextAsync());

        Assert.Contains("Client IP:", html, "The prerendered html carries no diagnostic report, so the page never ran on the server.");

        AssertReport(html, publicIps, signedIn: false, firstOnly: true);
    }

    /// <summary>The same question over <c>/dev-mcp</c>, from this process, which only the global admin may ask.</summary>
    [TestMethod, TestCategory(TestCategories.Api)]
    public async Task DevMcp_Should_ReportThisMachinesPublicIp_AndItsSession()
    {
        var globalAdmin = await TestSiteAccounts.GlobalAdmin();
        var publicIps = await PublicIpProvider.Resolve(TestContext.CancellationToken);

        var report = await globalAdmin.Mcp.GetDiagnosticReport(TestContext.CancellationToken);

        Assert.Contains("Via: DevMcp", report, $"GetDiagnosticReport doesn't say which path it came in on. Report:{Environment.NewLine}{report}");

        AssertReport(report, publicIps, signedIn: true, firstOnly: true, sessionId: globalAdmin.Client.SessionId);
    }

    private static void AssertReport(string report, IReadOnlyCollection<string> publicIps, bool signedIn, bool firstOnly = false, Guid? sessionId = null)
    {
        var reportedIps = ClientIpLine().Matches(report).Select(match => PublicIpProvider.Normalize(match.Groups[1].Value)).ToArray();

        Assert.IsNotEmpty(reportedIps, $"No 'Client IP' line in:{Environment.NewLine}{report}");

        var reportedIp = firstOnly ? reportedIps[0] : reportedIps.Single();

        Assert.Contains(reportedIp, publicIps,
            $"The api reported '{reportedIp}' as the caller's address, which is none of [{string.Join(", ", publicIps)}]. Report:{Environment.NewLine}{report}");

        Assert.Contains($"IsAuthenticated: {signedIn.ToString().ToLowerInvariant()}", report,
            $"The report doesn't say the call was {(signedIn ? "signed in" : "anonymous")}. Report:{Environment.NewLine}{report}");

        var sessionIds = UserSessionIdLine().Matches(report).Select(match => Guid.Parse(match.Groups[1].Value)).ToArray();

        if (signedIn is false)
        {
            Assert.IsEmpty(sessionIds, $"An anonymous call was reported with a user session. Report:{Environment.NewLine}{report}");
        }
        else
        {
            Assert.HasCount(1, sessionIds, $"A signed in call has to name exactly one user session. Report:{Environment.NewLine}{report}");

            if (sessionId is not null)
                Assert.AreEqual(sessionId.Value, sessionIds[0], "The report names a session other than the caller's.");
        }
    }

    /// <summary>Stops at the closing tag too: the raw prerendered html has no whitespace between the address and it.</summary>
    [GeneratedRegex(@"Client IP:\s*([^\s<]+)")]
    private static partial Regex ClientIpLine();

    /// <summary>With the colon: the device context above the server's sections lists a UserSessionId of its own.</summary>
    [GeneratedRegex(@"UserSessionId:\s*([0-9a-fA-F-]{36})")]
    private static partial Regex UserSessionIdLine();
}
