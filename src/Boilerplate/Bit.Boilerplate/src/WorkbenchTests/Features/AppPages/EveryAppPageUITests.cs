//+:cnd:noEmit
using Boilerplate.WorkbenchTests.Features.Chrome;
//#if (multitenant == true)
using Boilerplate.Workbench.Infrastructure.Services.StandIns;
//#endif

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>Every page of the app the catalog lists opens in a view on the stand-ins of its server, without an error and within a phone's width.</summary>
[TestClass, TestCategory("UITest")]
public class EveryAppPageUITests : AppViewPageTest
{
    private ILocator Errors => View().GetByRole(AriaRole.Alert).Filter(new() { HasTextRegex = new Regex($"{Regex.Escape(AppStrings.SomethingWentWrong)}|{Regex.Escape(WorkbenchStrings.PageFailed)}") });

    private ILocator ErrorSnacks => View().Locator(".bit-snb-itm");

    [TestMethod]
    public async Task EveryPageOfTheApp_Should_OpenWithoutAnErrorAndFitAPhonesWidth()
    {
        foreach (var page in WorkbenchPageCatalog.Pages.Where(page => page.AppPageType is not null))
        {
            await OpenWorkbench(page.Key, "?device=iphone-se");

            Assert.IsTrue(await View().Locator("html").EvaluateAsync<bool>("() => window.__workbenchReady === true"), $"{page.Key} didn't settle.");
            await Expect(Errors).ToHaveCountAsync(0, new() { Timeout = 1_000 });
            await Expect(ErrorSnacks).ToHaveCountAsync(0, new() { Timeout = 1_000 });

            // The page and the app shell's scroller: a grid or a shelf scrolls sideways inside itself on purpose.
            var overflow = await View().Locator("html").EvaluateAsync<int>("html => Math.max(...[html, document.getElementById('BitAppShell-container')].filter(e => e).map(e => e.scrollWidth - e.clientWidth))");

            Assert.IsLessThanOrEqualTo(1, overflow, $"{page.Key} scrolls sideways on a phone.");
        }
    }

    //#if (multitenant == true)
    [TestMethod]
    public async Task ATenantPageThatAsksFirst_Should_AskToConfirmItsTheUser()
    {
        var question = View().GetByText(AppStrings.ElevatedAccessTitle, new() { Exact = true });

        await OpenAskingFirst("all-tenants");

        await Expect(question).ToBeVisibleAsync();

        await OpenAskingFirst("my-tenants");

        await Expect(question).ToHaveCountAsync(0);

        await CreateATenant("new-shop");

        await Expect(question).ToBeVisibleAsync();

        async Task OpenAskingFirst(string page)
        {
            await OpenWorkbench(page);
            await Press(Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SettingsConfirmAsk, Exact = true }));
            await WaitForTheViewToReloadWith($"{WorkbenchScenario.SwitchQueryPrefix}{WorkbenchElevation.Switch}={WorkbenchElevation.AskCase}");
        }
    }

    [TestMethod]
    public async Task ATakenTenantName_Should_BeSaidUnderItsField()
    {
        await OpenWorkbench("my-tenants");

        await CreateATenant("hoorn-shop");

        await Expect(View().GetByText(string.Format(CultureInfo.CurrentCulture, AppStrings.DuplicateTenantName, "hoorn-shop"), new() { Exact = true })).ToBeVisibleAsync();
    }

    private async Task CreateATenant(string name)
    {
        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.CreateNewTenant, Exact = true }));
        await View().GetByRole(AriaRole.Textbox, new() { Name = AppStrings.Name, Exact = true }).FillAsync(name);
        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }));
    }

    //#endif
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
