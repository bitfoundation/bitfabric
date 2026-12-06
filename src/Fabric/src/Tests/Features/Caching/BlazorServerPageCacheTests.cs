using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bit.Fabric.Server.Web.Infrastructure.Services;
using Microsoft.AspNetCore.DataProtection;

namespace Bit.Fabric.Tests.Features.Caching;

/// <summary>
/// A page that carries a Blazor Server or Auto component holds, in its component markers, the ticket a circuit starts
/// with. ASP.NET Core protects it to expire 5 minutes after the page is rendered and marks the page no-store; this app's
/// tickets never expire (See NonExpiringCircuitTickets), so the page is kept as [AppResponseCache] says, and every visitor
/// of the kept copy starts a circuit with its ticket (See CachedBlazorServerPageUITests).
/// </summary>
[TestClass, TestCategory("IntegrationTest"), TestCategory("Caching")]
public partial class BlazorServerPageCacheTests
{
    /// <summary>An ordinary browser: a crawler or Lighthouse user agent is excluded from the shared caches anyway.</summary>
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ABlazorServerPage_Should_BeKeptByEveryCache_WithATicketThatNeverExpires()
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

        var (firstHeaders, firstTicket) = await GetPage(visitorHttpClient);
        var (secondHeaders, secondTicket) = await GetPage(visitorHttpClient);

        // Non-vacuity: the page under test is one [AppResponseCache] offers to the output cache and the CDN edge.
        var decision = string.Concat(secondHeaders.GetValues("App-Cache-Response"));
        Assert.DoesNotContain("Output:-1", decision, "The page under test was not offered to the output cache at all.");
        Assert.DoesNotContain("Edge:-1", decision, "The page under test was not offered to the CDN edge at all.");

        Assert.AreEqual(firstTicket, secondTicket, "The second visitor got the copy the output cache kept.");
        foreach (var headers in new[] { firstHeaders, secondHeaders })
        {
            Assert.IsNotNull(headers.CacheControl);
            Assert.IsFalse(headers.CacheControl.NoStore, "The policy's Cache-Control holds over the no-store Blazor writes, on the kept copy too.");
            Assert.IsNotNull(headers.CacheControl.SharedMaxAge, "The page is offered to the CDN.");
            Assert.IsTrue(headers.Contains("Cache-Tag"), "The page is kept under its tag, which purges it.");
        }

        // ASP.NET Core still protects the ticket under this purpose with a time-limited protector, and the one this app hands
        // it writes the ticket as never expiring. An ASP.NET Core that changed either fails here rather than in a kept page.
        var protector = server.WebApp.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(NonExpiringCircuitTickets.TicketPurpose)
            .ToTimeLimitedDataProtector();
        protector.Unprotect(Convert.FromBase64String(firstTicket), out var expiration);
        Assert.AreEqual(DateTimeOffset.MaxValue, expiration, "The ticket expires.");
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

        // The marker is JSON, which escapes the ticket's + as +.
        using var descriptor = JsonDocument.Parse($"\"{ticket.Groups["descriptor"].Value}\"");
        return (response.Headers, descriptor.RootElement.GetString()!);
    }

    [GeneratedRegex("""<!--Blazor:\{"type":"server".*?"descriptor":"(?<descriptor>[^"]+)""")]
    private static partial Regex CircuitTicket();
}
