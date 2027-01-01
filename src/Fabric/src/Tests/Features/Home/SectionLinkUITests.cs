using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// A link to a section of one of bitfabric.co's pages (bitfabric-internal/specs/home-page.md, 2026-11-09). Without a retry,
/// which would hide a page that only sometimes leaves its section.
/// </summary>
[TestClass, TestCategory("UITest")]
public class SectionLinkUITests : AppPageTest
{
    /// <summary>
    /// The page opens at the section at once, before it comes alive, and stays there as it does: a page still gliding down
    /// then would stop where it is.
    /// </summary>
    [TestMethod]
    [DataRow("/", "ah-cost", "cost")]
    [DataRow(LandingRoutes.Pricing, "questions", "questions")]
    public async Task ALinkToASection_Should_OpenThePageThere_AndKeepIt(string path, string elementId, string anchor)
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        // The page stays as the server drew it until the browser has begun to scroll
        var hasScrolled = new TaskCompletionSource();
        await Page.RouteAsync(new Regex("/_blazor/negotiate"), async route =>
        {
            await hasScrolled.Task;
            await route.ContinueAsync();
        });
        await Page.AddInitScriptAsync("""
            window.stops = [];
            (function watch() {
                const top = document.getElementById('BitAppShell-container')?.scrollTop ?? 0;
                if (top > 0 && top !== window.stops.at(-1)) window.stops.push(top);
                requestAnimationFrame(watch);
            })();
            """);

        await Page.GotoAsync(new Uri(server.Address, $"/en-US{path}#{anchor}").ToString(), new() { WaitUntil = WaitUntilState.Commit });
        await Page.WaitForFunctionAsync("() => window.stops.length > 0");
        hasScrolled.SetResult();

        await Page.WaitForBlazorInteractive();
        await Page.WaitForTimeoutAsync(1500);

        await Expect(Page.Locator($"#{elementId}")).ToBeInViewportAsync();
        var stops = await Page.EvaluateAsync<double[]>("() => window.stops");
        Assert.IsTrue(stops.All(stop => Math.Abs(stop - stops[^1]) < 400), $"The page moved through {string.Join(", ", stops.Select(stop => $"{stop:N0}"))} on its way to the section.");
    }
}
