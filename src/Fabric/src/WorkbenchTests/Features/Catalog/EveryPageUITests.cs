using Bit.Fabric.Workbench.Components.Pages.AppPages;
using Bit.Fabric.WorkbenchTests.Features.Chrome;

namespace Bit.Fabric.WorkbenchTests.Features.Catalog;

/// <summary>Every page the catalog lists opens in a view on the stand-ins of its server, without an error and within a phone's width.</summary>
[TestClass, TestCategory("UITest")]
public class EveryPageUITests : AppViewPageTest
{
    // The error card's page shows an error on purpose (See ErrorCardUITests).
    private static IEnumerable<string> PageKeys => WorkbenchPageCatalog.Pages.Select(page => page.Key).Where(key => key is not ErrorCardHost.PageKey);

    private ILocator Errors => View().GetByRole(AriaRole.Alert).Filter(new() { HasTextRegex = new Regex($"{Regex.Escape(AppStrings.SomethingWentWrong)}|{Regex.Escape(WorkbenchStrings.PageFailed)}") });

    private ILocator ErrorSnacks => View().Locator(".bit-snb-itm");

    [TestMethod]
    [DynamicData(nameof(PageKeys))]
    public async Task EveryPage_Should_OpenWithoutAnErrorAndFitAPhonesWidth(string pageKey)
    {
        await OpenWorkbench(pageKey, "?device=iphone-se");

        Assert.IsTrue(await View().Locator("html").EvaluateAsync<bool>("() => window.__workbenchReady === true"), "The page didn't settle.");
        await Expect(Errors).ToHaveCountAsync(0, new() { Timeout = 1_000 });
        await Expect(ErrorSnacks).ToHaveCountAsync(0, new() { Timeout = 1_000 });

        // The page and the app shell's scroller: a grid or a shelf scrolls sideways inside itself on purpose.
        var overflow = await View().Locator("html").EvaluateAsync<int>("html => Math.max(...[html, document.getElementById('BitAppShell-container')].filter(e => e).map(e => e.scrollWidth - e.clientWidth))");

        Assert.IsLessThanOrEqualTo(1, overflow, "The page scrolls sideways on a phone.");
    }

    [TestMethod]
    public async Task TheConsentBanner_Should_ShowOnlyWhenTheViewAsksForIt()
    {
        var reject = View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Reject, Exact = true });

        await OpenWorkbench("settings");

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
}
