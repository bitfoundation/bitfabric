namespace Bit.Fabric.E2ETests.Features.ServiceWorker;

/// <summary>bit Fabric's pages are prerendered for every visit, so its service worker runs bit Bswup's AlwaysPrerender.</summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public partial class ServiceWorkerModeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ServiceWorker_Should_RunAlwaysPrerender()
    {
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

        var worker = await httpClient.GetStringAsync(TestSite.Page("service-worker.js"), TestContext.CancellationToken);

        // bit Bswup reads self.mode once the file has run, so the last assignment is the one it gets.
        var assigned = ModeAssignment().Matches(worker).Select(match => match.Groups["mode"].Value).LastOrDefault();

        Assert.AreEqual("AlwaysPrerender", assigned, $"{TestSite.Page("service-worker.js")} runs {assigned ?? "no mode"}.");
    }

    [GeneratedRegex(@"^\s*self\.mode\s*=\s*'(?<mode>\w+)'", RegexOptions.Multiline)]
    private static partial Regex ModeAssignment();
}
