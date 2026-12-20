using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.Server.Web.Infrastructure.Services;
using Microsoft.AspNetCore.DataProtection;
using LandingCircuitTickets = Bit.Fabric.LandingPage.Server.Infrastructure.Services.NonExpiringCircuitTickets;

namespace Bit.Fabric.Tests.Features.Caching;

/// <summary>
/// A page that carries a Blazor Server or Auto component holds, in its component markers, the ticket a circuit starts
/// with. ASP.NET Core protects it to expire 5 minutes after the page is rendered and marks the page no-store; the app's
/// tickets never expire (See NonExpiringCircuitTickets), so the page is kept as [AppResponseCache] says, and every visitor
/// of the kept copy starts a circuit of their own with its ticket: each circuit reads it once.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class KeptPagesStartEveryVisitorsCircuitTests : AppPageTest
{
    [TestMethod]
    public async Task KeptPagesStartEveryVisitorsCircuit()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
            configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
        }).Start(TestContext.CancellationToken);

        var url = new Uri(server.WebAppAddress, PageUrls.About).ToString();

        var first = await Visit(Page, url);

        await using var secondVisitor = await NewBrowserContext(Browser);
        var second = await Visit(await secondVisitor.NewPageAsync(), url);

        // Non-vacuity: the page under test is one [AppResponseCache] offers to the output cache and the CDN edge.
        var decision = second.Headers["app-cache-response"];
        Assert.DoesNotContain("Output:-1", decision, "The page under test was not offered to the output cache at all.");
        Assert.DoesNotContain("Edge:-1", decision, "The page under test was not offered to the CDN edge at all.");

        Assert.AreEqual(first.Ticket, second.Ticket, "The second visitor got the copy the output cache kept.");
        foreach (var headers in new[] { first.Headers, second.Headers })
        {
            var cacheControl = CacheControlHeaderValue.Parse(headers["cache-control"]);
            Assert.IsFalse(cacheControl.NoStore, "The policy's Cache-Control holds over the no-store Blazor writes, on the kept copy too.");
            Assert.IsNotNull(cacheControl.SharedMaxAge, "The page is offered to the CDN.");
            Assert.IsTrue(headers.ContainsKey("cache-tag"), "The page is kept under its tag, which purges it.");
        }

        // ASP.NET Core still protects the ticket under this purpose with a time-limited protector, and the one the app hands
        // it writes the ticket as never expiring. An ASP.NET Core that changed either fails here rather than in a kept page.
        var protector = server.WebApp.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(NonExpiringCircuitTickets.TicketPurpose)
            .ToTimeLimitedDataProtector();
        protector.Unprotect(Convert.FromBase64String(first.Ticket), out var expiration);
        Assert.AreEqual(DateTimeOffset.MaxValue, expiration, "The ticket expires.");
    }

    /// <summary>
    /// bitfabric.co's pages, kept by the output cache and the CDN for a day (See [LandingResponseCache] on each), start every
    /// visitor's circuit the same way: in Development the site runs on Blazor Server, and Production's Blazor Auto starts a
    /// first visit on one. That the CDN keeps them despite the no-store Blazor writes is PublicPagesReachTheEdgeCacheTests'.
    /// </summary>
    [TestMethod]
    public async Task TheSitesKeptPagesStartEveryVisitorsCircuit()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        var url = new Uri(server.Address, LandingRoutes.About).ToString();

        var first = await Visit(Page, url);

        await using var secondVisitor = await NewBrowserContext(Browser);
        var second = await Visit(await secondVisitor.NewPageAsync(), url);

        Assert.AreEqual(first.Ticket, second.Ticket, "The second visitor got the copy the output cache kept.");

        var protector = server.App.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(LandingCircuitTickets.TicketPurpose)
            .ToTimeLimitedDataProtector();
        protector.Unprotect(Convert.FromBase64String(first.Ticket), out var expiration);
        Assert.AreEqual(DateTimeOffset.MaxValue, expiration, "The ticket expires.");
    }

    /// <summary>Opens the page and waits for its circuit to render it, which it does only with a ticket it accepts.</summary>
    private static async Task<(Dictionary<string, string> Headers, string Ticket)> Visit(IPage page, string url)
    {
        var response = await page.GotoAsync(url) ?? throw new AssertFailedException("The page didn't load.");
        var ticket = CircuitTicket().Match(await response.TextAsync());
        Assert.IsTrue(ticket.Success, "The page carries no Blazor Server component.");

        await page.WaitForBlazorInteractive();
        Assert.IsTrue(await page.IsBlazorInteractive(), "The page's circuit started.");

        // The marker is JSON, which escapes the ticket's + as +.
        using var descriptor = JsonDocument.Parse($"\"{ticket.Groups["descriptor"].Value}\"");
        return (await response.AllHeadersAsync(), descriptor.RootElement.GetString()!);
    }

    [GeneratedRegex("""<!--Blazor:\{"type":"server".*?"descriptor":"(?<descriptor>[^"]+)""")]
    private static partial Regex CircuitTicket();
}
