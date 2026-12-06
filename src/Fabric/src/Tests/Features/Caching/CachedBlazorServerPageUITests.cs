using System.Text.RegularExpressions;

namespace Bit.Fabric.Tests.Features.Caching;

/// <summary>
/// The output cache keeps a page with a Blazor Server component (See BlazorServerPageCacheTests), and every visitor it
/// hands the kept copy to starts a circuit of their own with the ticket in it: each circuit reads the ticket once.
/// </summary>
[TestClass, TestCategory("UITest"), TestCategory("Caching"), Retry(2)]
public partial class CachedBlazorServerPageUITests : AppPageTest
{
    /// <summary>
    /// The renderer stamps a _bl_ attribute on each element it registers a handler for, and a pre-rendered page has none
    /// until its circuit has rendered it (See WaitForBlazorInteractive, which doesn't fail when it never comes).
    /// </summary>
    private const string isInteractive = "() => [...document.querySelectorAll('*')].some(e => e.getAttributeNames().some(n => n.startsWith('_bl_')))";

    [TestMethod]
    public async Task AKeptCopyOfABlazorServerPage_Should_StartACircuitForEachVisitor()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
        }).Start(TestContext.CancellationToken);

        var url = new Uri(server.WebAppAddress, PageUrls.Terms).ToString();

        var firstTicket = await Visit(Page, url);

        await using var secondVisitor = await Browser.NewContextAsync(ContextOptions());
        secondVisitor.SetDefaultTimeout((float)TimeSpan.FromMinutes(1).TotalMilliseconds);
        var secondTicket = await Visit(await secondVisitor.NewPageAsync(), url);

        Assert.AreEqual(firstTicket, secondTicket, "The second visitor got the copy the output cache kept.");
    }

    private static async Task<string> Visit(IPage page, string url)
    {
        var response = await page.GotoAsync(url) ?? throw new AssertFailedException("The page didn't load.");
        var ticket = CircuitTicket().Match(await response.TextAsync());
        Assert.IsTrue(ticket.Success, "The page carries no Blazor Server component.");

        await page.WaitForFunctionAsync(isInteractive);

        return ticket.Groups["descriptor"].Value;
    }

    [GeneratedRegex("""<!--Blazor:\{"type":"server".*?"descriptor":"(?<descriptor>[^"]+)""")]
    private static partial Regex CircuitTicket();
}
