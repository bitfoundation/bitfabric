//+:cnd:noEmit
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace Boilerplate.Tests.Features.Caching;

/// <summary>
/// A page that carries a Blazor Server or Auto component holds, in its component markers, a ticket the browser starts
/// its circuit with, which expires after 5 minutes. Blazor marks such a page no-store, but the output cache reads no
/// Cache-Control of its own, so it kept the page and handed every later visitor the first one's ticket (See
/// AppResponseCachePolicy.IsResponseCacheable).
/// </summary>
[TestClass, TestCategory("IntegrationTest"), TestCategory("Caching")]
public partial class BlazorServerPageCacheTests
{
    /// <summary>An ordinary browser: a crawler or Lighthouse user agent is excluded from the shared caches anyway.</summary>
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ABlazorServerPage_Should_GiveEachVisitorAFreshCircuitTicket()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
            configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
        }).Start(TestContext.CancellationToken);

        using var visitorHttpClient = new HttpClient { BaseAddress = server.WebAppAddress };

        var (_, firstTicket) = await GetPage(visitorHttpClient);
        var (secondHeaders, secondTicket) = await GetPage(visitorHttpClient);

        // Non-vacuity: the page under test is one [AppResponseCache] offers to the output cache and the CDN edge.
        var decision = string.Concat(secondHeaders.GetValues("App-Cache-Response"));
        Assert.DoesNotContain("Output:-1", decision, "The page under test was not offered to the output cache at all.");
        Assert.DoesNotContain("Edge:-1", decision, "The page under test was not offered to the CDN edge at all.");

        Assert.AreNotEqual(firstTicket, secondTicket, "The output cache handed the second visitor the first one's circuit ticket.");
        Assert.IsNotNull(secondHeaders.CacheControl);
        Assert.IsTrue(secondHeaders.CacheControl.NoStore, "A Blazor Server page tells the browser and the CDN not to keep it.");
        Assert.IsNull(secondHeaders.CacheControl.SharedMaxAge, "A Blazor Server page is offered to no CDN.");
        Assert.IsFalse(secondHeaders.Contains("Cache-Tag"), "Nothing is cached under the page's tag.");
    }

    private async Task<(HttpResponseHeaders Headers, string Ticket)> GetPage(HttpClient httpClient)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, PageUrls.Terms);
        request.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        var ticket = CircuitTicket().Match(html);
        Assert.IsTrue(ticket.Success, "The page carries no Blazor Server component.");

        return (response.Headers, ticket.Groups["descriptor"].Value);
    }

    [GeneratedRegex("""<!--Blazor:\{"type":"server".*?"descriptor":"(?<descriptor>[^"]+)""")]
    private static partial Regex CircuitTicket();
}
