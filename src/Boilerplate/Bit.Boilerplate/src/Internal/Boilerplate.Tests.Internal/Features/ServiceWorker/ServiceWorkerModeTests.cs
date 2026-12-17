namespace Boilerplate.Tests.Internal.Features.ServiceWorker;

/// <summary>
/// Each demo shows one of bit Bswup's modes, and the Blazor modes board links each mode to its demo. Server.Web's App.razor
/// hands the worker its mode in the worker's url, from WebAppRender:ServiceWorkerMode in the appsettings.json the demo's
/// host keeps (cd-demo-*.yml never deploys one). TodoOffline, the standalone client, hands it none, so its worker runs the
/// default service-worker.published.js gives a project made with the offline database: FullOffline. AdminPanel runs the
/// NoPrerender every other project ships with, Sales the AlwaysPrerender a store made with the Sales module ships with,
/// and Todo InitialPrerender.
/// </summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public partial class ServiceWorkerModeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(App.TodoOffline, "FullOffline", DisplayName = nameof(App.TodoOffline))]
    [DataRow(App.AdminPanel, "NoPrerender", DisplayName = nameof(App.AdminPanel))]
    [DataRow(App.Todo, "InitialPrerender", DisplayName = nameof(App.Todo))]
    [DataRow(App.Sales, "AlwaysPrerender", DisplayName = nameof(App.Sales))]
    public async Task ServiceWorker_Should_RunTheModeItsDemoShows(App app, string mode)
    {
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        // A request without a browser's user agent is a crawler's, which gets the page without its scripts.
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36");

        var address = new Uri(DeployedApps.AddressOf(app));
        var page = await httpClient.GetStringAsync(address, TestContext.CancellationToken);

        var bswupScript = BswupScript().Match(page);
        Assert.IsTrue(bswupScript.Success, $"{address} loads no bit Bswup.");

        var assigned = PassedMode().Match(bswupScript.Value) is { Success: true } passed
            ? passed.Groups["mode"].Value
            : DefaultMode().Match(await httpClient.GetStringAsync(new Uri(address, "service-worker.js"), TestContext.CancellationToken)) is { Success: true } byDefault
                ? byDefault.Groups["mode"].Value
                : null;

        Assert.AreEqual(mode, assigned, $"{address} runs its service worker in {assigned ?? "no mode"}.");
    }

    [GeneratedRegex(@"<script[^>]*bit-bswup\.js[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BswupScript();

    [GeneratedRegex(@"\ssw=""[^""]*[?&;]mode=(?<mode>\w+)")]
    private static partial Regex PassedMode();

    [GeneratedRegex(@"searchParams\.get\('mode'\)\s*\|\|\s*'(?<mode>\w+)'")]
    private static partial Regex DefaultMode();
}
