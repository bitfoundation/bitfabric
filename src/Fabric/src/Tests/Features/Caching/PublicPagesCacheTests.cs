namespace Bit.Fabric.Tests.Features.Caching;

/// <summary>
/// bitfabric.co's public pages say the same to every visitor, so the output cache and the CDN keep them ([AppResponseCache]),
/// and the service worker's AlwaysPrerender takes each load from there rather than from a pre-render.
/// </summary>
[TestClass, TestCategory("IntegrationTest"), TestCategory("Caching")]
public class PublicPagesCacheTests
{
    /// <summary>An ordinary browser: a crawler or Lighthouse user agent is excluded from the shared caches anyway.</summary>
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(PageUrls.Home)]
    [DataRow(PageUrls.Features)]
    [DataRow(PageUrls.Pricing)]
    [DataRow(PageUrls.Cli)]
    [DataRow(PageUrls.NewProject)]
    [DataRow(PageUrls.SetupProject)]
    public async Task APublicPage_Should_BeKeptByTheOutputCacheAndTheCdn(string page)
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
            configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
        }).Start(TestContext.CancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };
        using var request = new HttpRequestMessage(HttpMethod.Get, page);
        request.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);

        using var response = await visitor.SendAsync(request, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        var decision = string.Concat(response.Headers.GetValues("App-Cache-Response"));
        Assert.DoesNotContain("Output:-1", decision, "The page isn't offered to the output cache.");
        Assert.DoesNotContain("Edge:-1", decision, "The page isn't offered to the CDN.");
        Assert.IsNotNull(response.Headers.CacheControl);
        Assert.IsFalse(response.Headers.CacheControl.NoStore, "The page tells the CDN not to keep it.");
        Assert.IsNotNull(response.Headers.CacheControl.SharedMaxAge, "The page tells the CDN how long to keep it.");
    }
}
