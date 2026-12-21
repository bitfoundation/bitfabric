namespace Bit.Fabric.E2ETests.Features.ServiceWorker;

/// <summary>bit Fabric's pages are prerendered for every visit, so the page registers its service worker in bit Bswup's AlwaysPrerender.</summary>
[TestClass, TestCategory(TestCategories.Api), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class ServiceWorkerModeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ServiceWorker_Should_RunAlwaysPrerender()
    {
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

        var page = await httpClient.GetStringAsync(TestSite.WebApp, TestContext.CancellationToken);

        var match = RegisteredMode().Match(page);
        var mode = match.Success ? match.Groups["mode"].Value : null;

        Assert.AreEqual("AlwaysPrerender", mode, $"{TestSite.WebApp} registers its service worker with {mode ?? "no mode"}.");
    }

    [GeneratedRegex(@"service-worker\.js\?[^""']*\bmode=(?<mode>\w+)")]
    private static partial Regex RegisteredMode();
}
