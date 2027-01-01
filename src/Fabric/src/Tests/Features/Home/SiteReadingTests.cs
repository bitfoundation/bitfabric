using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>The site's pages with a phone's largest letters, and the amounts on them in the visitor's language.</summary>
[TestClass, TestCategory("UITest")]
public partial class SiteReadingTests : AppPageTest
{
    [TestMethod]
    public async Task APage_Should_FitAPhone_WithLettersTwiceAsLarge()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);
        await Page.SetViewportSizeAsync(390, 850);
        var browser = await Context.NewCDPSessionAsync(Page);
        await browser.SendAsync("Page.setFontSizes", new() { ["fontSizes"] = new Dictionary<string, object> { ["standard"] = 32, ["fixed"] = 26 } });

        string[] pages = [LandingRoutes.Home, LandingRoutes.Features, LandingRoutes.Pricing, LandingRoutes.Cost, LandingRoutes.Trust, LandingRoutes.Cli,
            LandingRoutes.FeatureAudit, LandingRoutes.Compare, LandingRoutes.CompareLovable, LandingRoutes.ForClaudeCode, LandingRoutes.Terms, LandingRoutes.PrivacyPolicy];
        List<string> wide = [];

        foreach (var page in pages)
        {
            await Page.GotoAsync(new Uri(server.Address, $"/de-DE{page}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

            foreach (var element in await Page.EvaluateAsync<string[]>(findWideElementsScript))
                wide.Add($"{page}: {element}");
        }

        Assert.IsEmpty(wide, string.Join(Environment.NewLine, wide));
    }

    [TestMethod]
    [DataRow("en-US", "€2,000", "€4.40")]
    [DataRow("de-DE", "2.000\u00A0€", "4,40\u00A0€")]
    [DataRow("nl-NL", "€2.000", "€4,40")]
    [DataRow("fa-IR", "\u2066€2,000\u2069", "\u2066€4.40\u2069")]
    public void AnAmount_Should_ReadAsTheLanguageWritesIt(string culture, string whole, string cents)
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = LandingCultures.GetCultureInfo(culture);

        Assert.AreEqual(whole, AppPricing.Euros(2000));
        Assert.AreEqual(cents, AppPricing.Euros(4.4m));
    }

    /// <summary>What is wider than the screen, except what scrolls on its own or is cut on purpose, and a title's link icon, which hangs beside it.</summary>
    private const string findWideElementsScript = """
        async () => {
            await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
            const isCut = element => {
                for (let box = element.parentElement; box && box.tagName !== 'MAIN'; box = box.parentElement)
                    if (getComputedStyle(box).overflowX !== 'visible') return true;
                return false;
            };
            return [...document.querySelectorAll('main :not(.ahb-icon)')]
                .filter(element => { const box = element.getBoundingClientRect(); return box.width > 2 && box.right > innerWidth + 1 && !isCut(element); })
                .map(element => `${element.tagName.toLowerCase()}.${[...element.classList].join('.')} ends at ${Math.round(element.getBoundingClientRect().right)}px`);
        }
        """;
}
