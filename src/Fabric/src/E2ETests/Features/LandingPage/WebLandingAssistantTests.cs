namespace Bit.Fabric.E2ETests.Features.LandingPage;

/// <summary>
/// bitfabric.co's assistant, on the landing page, which is apart from the app: a visitor asks it and gets an answer from
/// the app's api and its hub, never from the landing page's own host, with no error in the console and nothing the page's
/// Content-Security-Policy refuses. On Blazor Auto a first visit runs on the server, which calls the api itself, and a
/// later one on WebAssembly, where the browser does.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WebLandingAssistantTests : AppPageTest
{
    private const string question = "What is bit Fabric?";

    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.IgnoreHTTPSErrors = false;

        return options;
    }

    [TestMethod]
    [DataRow(false, DisplayName = "On the server")]
    [DataRow(true, DisplayName = "On WebAssembly")]
    public async Task TheAssistant_Should_AnswerAVisitorThroughTheAppsApi(bool onWebAssembly)
    {
        await Page.AddInitScriptAsync("""
            window.__cspViolations = [];
            document.addEventListener('securitypolicyviolation', e => e.disposition === 'enforce' && window.__cspViolations.push(`${e.effectiveDirective} blocked ${e.blockedURI} (${e.sourceFile}:${e.lineNumber})`));
            """);

        List<string> errors = [];
        Page.Console += (_, message) =>
        {
            if (message.Type is "error")
            {
                lock (errors) errors.Add(message.Text);
            }
        };
        Page.PageError += (_, error) =>
        {
            lock (errors) errors.Add(error);
        };

        await Page.GotoAsync(TestSite.LandingPage.ToString());
        await Page.WaitForBlazorInteractive();

        var isBlazorAuto = await IsBlazorAuto();

        if (onWebAssembly is false && isBlazorAuto is false)
            Assert.Inconclusive($"{TestSite.LandingPage} runs on WebAssembly from the first visit, which the other row covers.");

        if (onWebAssembly && isBlazorAuto)
        {
            await ReloadOnWebAssembly();
        }

        List<(string Type, Uri Url)> requests = [];
        Page.Request += (_, request) =>
        {
            if (request.ResourceType is "fetch" or "xhr")
            {
                lock (requests) requests.Add((request.ResourceType, new Uri(request.Url)));
            }
        };
        Page.WebSocket += (_, socket) =>
        {
            lock (requests) requests.Add(("websocket", new Uri(socket.Url)));
        };

        var panel = await OpenAssistant();
        var messageBox = panel.Locator("textarea").Last;

        await messageBox.FillAsync(question);
        await messageBox.PressAsync("Enter");

        await Expect(panel.Locator("article[data-role='user']").Last).ToContainTextAsync(question);

        // The reply is busy while it streams; an error would show in it as an alert
        var answer = panel.Locator("article[data-role='assistant']").Last;
        await Expect(answer).ToHaveAttributeAsync("aria-busy", "false", new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });
        await Expect(answer).ToContainTextAsync(new Regex(@"\S"));
        await Expect(answer.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);

        (string Type, Uri Url)[] sent;
        lock (requests) sent = [.. requests];

        foreach (var (type, url) in sent)
        {
            TestContext.WriteLine($"{type} {url}");
        }

        var toTheLandingPage = sent.Where(request => request.Url.Host == TestSite.LandingPage.Host && IsStaticFile(request.Url) is false && IsTelemetry(request.Url) is false).ToArray();
        Assert.IsEmpty(toTheLandingPage, $"The assistant called the landing page's own host:{Environment.NewLine}{string.Join(Environment.NewLine, toTheLandingPage)}");

        if (onWebAssembly)
        {
            Assert.Contains(request => request.Type is "websocket" && request.Url.Host == TestSite.Api.Host && request.Url.AbsolutePath == "/app-hub", sent,
                $"The assistant's hub isn't {TestSite.Api}app-hub:{Environment.NewLine}{string.Join(Environment.NewLine, sent)}");
        }

        var violations = await Page.EvaluateAsync<string[]>("window.__cspViolations");
        Assert.IsEmpty(violations, string.Join(Environment.NewLine, violations));

        lock (errors)
        {
            Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        }
    }

    /// <summary>
    /// The assistant's floating button, clicked until its panel opens and the chat in it, which loads its libraries and
    /// connects to the hub first, shows its message box: a click landing before the page is interactive does nothing.
    /// </summary>
    private async Task<ILocator> OpenAssistant()
    {
        var panel = Page.Locator(".panel-cnt");
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(2);

        while (await panel.IsVisibleAsync() is false)
        {
            await Page.Locator(".open-panel-button").ClickAsync();

            try
            {
                await Expect(panel).ToBeVisibleAsync(new() { Timeout = 5_000 });
            }
            catch (PlaywrightException) when (DateTimeOffset.UtcNow < deadline)
            {
            }
        }

        await Expect(panel.Locator("textarea").Last).ToBeVisibleAsync(new() { Timeout = (float)TimeSpan.FromMinutes(1).TotalMilliseconds });

        return panel;
    }

    private async Task<bool> IsBlazorAuto()
    {
        var html = await (await Page.APIRequest.GetAsync(Page.Url)).TextAsync();

        return html.Contains("\"type\":\"auto\"", StringComparison.Ordinal);
    }

    /// <summary>
    /// Blazor keeps the hash of the WebAssembly app it downloaded under keys starting with blazor-resource-hash, which tell
    /// the next visit to start WebAssembly.
    /// </summary>
    private async Task ReloadOnWebAssembly()
    {
        await Page.WaitForFunctionAsync("() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash'))", null,
                                        new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });

        await Page.ReloadAsync();
        await Page.WaitForBlazorInteractive();
    }

    /// <summary>What the landing page serves of itself, such as the assemblies the chat loads as it opens.</summary>
    private static bool IsStaticFile(Uri url) => url.AbsolutePath.StartsWith("/_framework/", StringComparison.Ordinal)
                                                || url.AbsolutePath.StartsWith("/_content/", StringComparison.Ordinal);

    /// <summary>The page's own OTLP export of its logs, traces and metrics, which its host forwards to the dashboard.</summary>
    private static bool IsTelemetry(Uri url) => url.AbsolutePath is "/v1/logs" or "/v1/traces" or "/v1/metrics";
}
