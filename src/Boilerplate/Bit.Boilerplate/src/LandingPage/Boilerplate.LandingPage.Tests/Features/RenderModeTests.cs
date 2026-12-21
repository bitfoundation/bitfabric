using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Boilerplate.LandingPage.Server.Infrastructure.Services;

namespace Boilerplate.LandingPage.Tests.Features;

/// <summary>
/// Development runs the landing page on Blazor Server, as it does the app, so an edit shows without a WebAssembly
/// build; the deployed environments run it on Blazor Auto. Blazor writes the render mode into the page's
/// <c>&lt;!--Blazor:{"type":...}--&gt;</c> boot markers, which is what a browser starts the page from.
/// </summary>
[TestClass]
public partial class RenderModeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task InDevelopment_ThePage_Should_RunOnBlazorServer()
    {
        var html = await HomePageIn("Development");

        Assert.Contains("<!--Blazor:{\"type\":\"server\"", html, "Development runs the landing page on WebAssembly.");
        Assert.DoesNotContain("\"type\":\"webassembly\"", html);
    }

    [TestMethod]
    public async Task InProduction_ThePage_Should_RunOnBlazorAuto()
    {
        var html = await HomePageIn("Production");

        Assert.Contains("<!--Blazor:{\"type\":\"auto\"", html, "Production no longer runs the landing page on Blazor Auto.");
        Assert.DoesNotContain("\"type\":\"webassembly\"", html);
        Assert.DoesNotContain("\"type\":\"server\"", html);
    }

    /// <summary>
    /// A CDN keeps a page for ten minutes (See UseLandingStaticFiles), and the ticket its circuit starts with would expire
    /// five minutes after the page was rendered, unless the site writes it as never expiring (See NonExpiringCircuitTickets).
    /// </summary>
    [TestMethod]
    public async Task InProduction_ThePagesCircuitTicket_Should_NeverExpire()
    {
        await using var server = await new LandingTestServer().Start(environment: "Production");
        using var client = server.CreateClient();
        using var response = await client.GetAsync(LandingSites.All[0].Path, TestContext.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.IsNotNull(response.Headers.CacheControl?.SharedMaxAge, "A CDN keeps the page.");

        var ticket = CircuitTicket().Match(html);
        Assert.IsTrue(ticket.Success, "The page carries no Blazor Auto component.");

        // The marker is JSON, which escapes the ticket's + as \u002B.
        using var descriptor = JsonDocument.Parse($"\"{ticket.Groups["descriptor"].Value}\"");
        var protector = server.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(NonExpiringCircuitTickets.TicketPurpose)
            .ToTimeLimitedDataProtector();
        protector.Unprotect(Convert.FromBase64String(descriptor.RootElement.GetString()!), out var expiration);

        Assert.AreEqual(DateTimeOffset.MaxValue, expiration, "The ticket expires.");
    }

    private async Task<string> HomePageIn(string environment)
    {
        await using var server = await new LandingTestServer().Start(environment: environment);
        using var client = server.CreateClient();

        return await client.GetStringAsync(LandingSites.All[0].Path, TestContext.CancellationToken);
    }

    [GeneratedRegex("""<!--Blazor:\{"type":"auto".*?"descriptor":"(?<descriptor>[^"]+)""")]
    private static partial Regex CircuitTicket();
}
