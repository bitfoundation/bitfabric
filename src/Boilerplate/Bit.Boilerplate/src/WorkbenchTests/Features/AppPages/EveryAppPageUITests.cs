//+:cnd:noEmit
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>Every page of the app the catalog lists opens in a view on the stand-ins of its server, without an error.</summary>
[TestClass, TestCategory("UITest")]
public class EveryAppPageUITests : AppViewPageTest
{
    private ILocator Errors => View().GetByRole(AriaRole.Alert).Filter(new() { HasTextRegex = new Regex($"{Regex.Escape(AppStrings.SomethingWentWrong)}|{Regex.Escape(WorkbenchStrings.PageFailed)}") });

    private ILocator ErrorSnacks => View().Locator(".bit-snb-itm");

    [TestMethod]
    public async Task EveryPageOfTheApp_Should_OpenWithoutAnError()
    {
        foreach (var page in WorkbenchPageCatalog.Pages.Where(page => page.AppPageType is not null))
        {
            await OpenWorkbench(page.Key);

            Assert.IsTrue(await View().Locator("html").EvaluateAsync<bool>("() => window.__workbenchReady === true"), $"{page.Key} didn't settle.");
            await Expect(Errors).ToHaveCountAsync(0, new() { Timeout = 1_000 });
            await Expect(ErrorSnacks).ToHaveCountAsync(0, new() { Timeout = 1_000 });
        }
    }

    [TestMethod]
    public async Task EveryPageOfTheApp_Should_FitAPhonesWidth()
    {
        foreach (var page in WorkbenchPageCatalog.Pages.Where(page => page.AppPageType is not null))
        {
            await OpenWorkbench(page.Key, "?device=iphone-se");

            // The page and the app shell's scroller: a grid or a shelf scrolls sideways inside itself on purpose.
            var overflow = await View().Locator("html").EvaluateAsync<int>("html => Math.max(...[html, document.getElementById('BitAppShell-container')].filter(e => e).map(e => e.scrollWidth - e.clientWidth))");

            Assert.IsLessThanOrEqualTo(1, overflow, $"{page.Key} scrolls sideways on a phone.");
        }
    }

    //#if (appInsights == true || ads == true)
    [TestMethod]
    public async Task TheConsentBanner_Should_ShowOnlyWhenTheViewAsksForIt()
    {
        var reject = View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Reject, Exact = true });

        await OpenWorkbench("home");

        await Expect(reject).ToHaveCountAsync(0);

        await Press(Tools.GetByText(WorkbenchStrings.ConsentBanner, new() { Exact = true }));
        await WaitForTheViewToReloadWith("consent=ask");

        await Expect(reject).ToBeVisibleAsync();

        await Press(reject);

        await Expect(reject).ToHaveCountAsync(0);

        // As on a first visit, every time the view opens.
        await Page.ReloadAsync();
        await WaitForViews();

        await Expect(reject).ToBeVisibleAsync();
    }
    //#endif
}
