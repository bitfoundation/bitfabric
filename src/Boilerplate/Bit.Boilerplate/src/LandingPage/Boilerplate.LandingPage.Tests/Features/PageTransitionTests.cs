using Microsoft.Playwright;

namespace Boilerplate.LandingPage.Tests.Features;

/// <summary>A move between two pages fades once, and only once the next page is there (See landing.js).</summary>
[TestClass]
public class PageTransitionTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("BlazorServer")]
    [DataRow("BlazorWebAssembly")]
    public async Task AMoveToAnotherPage_Should_FadeOnceTheNextPageIsThere(string blazorMode)
    {
        await using var landing = await new LandingTestServer().Start(before: builder => builder.Configuration["WebAppRender:BlazorMode"] = blazorMode);

        using var playwright = await Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();

        // The address and the heading each fade starts with
        await page.AddInitScriptAsync("""
            window.fades = [];
            const start = document.startViewTransition.bind(document);
            document.startViewTransition = update => start(async () => {
                await update();
                fades.push(`${location.pathname} ${document.querySelector('main h1').textContent.trim()}`);
            });
            """);

        var site = LandingSites.All[0];
        await page.GotoAsync(new Uri(landing.Address, site.Path).ToString());
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        var home = await PageShown();
        await page.EvaluateAsync("() => window.sameDocument = true");

        await page.Locator($"footer a[href='{site.Path}/privacy']").First.ClickAsync();
        await FadesReach(1);
        var privacy = await PageShown();
        Assert.StartsWith($"{site.Path}/privacy ", privacy);

        await page.GoBackAsync();
        await FadesReach(2);

        // A section of the same page
        await page.Locator($"header a[href^='{site.Path}#']").First.ClickAsync();
        await page.WaitForURLAsync($"**{site.Path}#*");

        Assert.AreSequenceEqual(new[] { privacy, home }, await page.EvaluateAsync<string[]>("() => fades"));
        Assert.IsTrue(await page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The page never loads again.");

        Task<string> PageShown() => page.EvaluateAsync<string>("() => `${location.pathname} ${document.querySelector('main h1').textContent.trim()}`");
        Task FadesReach(int count) => page.WaitForFunctionAsync("count => fades.length === count", count);
    }
}
