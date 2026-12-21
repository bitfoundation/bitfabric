//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>The app's bottom bar in a view: what it lists, and moving between pages from it with the shell following.</summary>
[TestClass, TestCategory("UITest")]
public class BottomBarUITests : AppViewPageTest
{
    private ILocator BarLink(string name) => BottomBar.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    // Past five pages the bar shows four, and More holds the rest in a menu that leaves the bar for the end of the view's body.
    private Task OpenMore() => Press(BottomBar.GetByRole(AriaRole.Button, new() { Name = AppStrings.MoreTab, Exact = true }));

    private ILocator MoreLink(string name) => View().Locator(".app-more-list").GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    [TestMethod, EverySurface]
    public async Task TheBottomBar_Should_ListTheAppsOwnItemsOnly(WorkbenchSurface surface)
    {
        await OpenWorkbench("buildings");

        await Expect(BarLink(AppStrings.Home)).ToBeVisibleAsync();

        //#if (module == "Admin")
        await Expect(BarLink(AppStrings.Dashboard).First).ToBeVisibleAsync();
        //#endif

        await OpenMore();

        await Expect(MoreLink(AppStrings.Terms)).ToBeVisibleAsync();

        // The app's bar, as it ships; the Workbench adds no item of its own for the page in the view.
        await Expect(BarLink(WorkbenchStrings.BuildingsTitle)).ToHaveCountAsync(0);
        await Expect(MoreLink(WorkbenchStrings.BuildingsTitle)).ToHaveCountAsync(0);
    }

    [TestMethod, EverySurface]
    public async Task TheBottomBar_Should_LeaveOutWhatASignedOutVisitorCannotOpen(WorkbenchSurface surface)
    {
        await OpenWorkbench("settings", "?auth=signedout");

        await Expect(BarLink(AppStrings.Home)).ToBeVisibleAsync();
        await Expect(BarLink(WorkbenchStrings.SettingsTitle)).ToHaveCountAsync(0);

        //#if (module == "Admin")
        await Expect(BarLink(AppStrings.Dashboard)).ToHaveCountAsync(0);
        //#endif
    }

    //#if (module == "Admin")
    [TestMethod, EverySurface]
    public async Task TheBottomBarsDashboard_Should_MoveTheViewAndTheShellShouldFollow(WorkbenchSurface surface)
    {
        await OpenWorkbench("settings");

        await Press(BarLink(AppStrings.Dashboard).First);

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AppDashboardTitle);
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.DashboardRevenueByMonth, Exact = true })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/dashboard"));
    }

    [TestMethod, EverySurface]
    public async Task OnTheDashboard_TheBottomBar_Should_NotListItTwice(WorkbenchSurface surface)
    {
        await OpenWorkbench("settings");

        await Expect(BarLink(AppStrings.Dashboard).First).ToBeVisibleAsync();

        var links = await BarLink(AppStrings.Dashboard).CountAsync();

        await OpenWorkbench("dashboard");

        await Expect(BarLink(AppStrings.Dashboard)).ToHaveCountAsync(links);
    }
    //#endif

    [TestMethod, EverySurface]
    public async Task ABottomBarLinkToAPageThatIsNotHere_Should_LeaveTheViewOnItsPage(WorkbenchSurface surface)
    {
        await OpenWorkbench("settings");

        await OpenMore();
        await Press(MoreLink(AppStrings.About));

        await ExpectTheViewStillOn("settings", WorkbenchStrings.SettingsTitle);
        await Expect(View().GetByRole(AriaRole.Textbox, new() { Name = AppStrings.FullName, Exact = true })).ToBeVisibleAsync();
    }

    // On a phone the bar takes room from the page only at its top: it leaves the screen as the page scrolls down and is back
    // at the top, rather than covering the page all the way down.
    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task OnAPhone_TheBottomBar_Should_LeaveAsThePageScrollsDownAndComeBackAtItsTop(WorkbenchSurface surface)
    {
        var bar = Page.Locator(".app-bottom-bar");
        //#if (signalR == true)
        var chatButton = Page.Locator(".open-panel-button");
        //#endif

        // How far past the screen's edge the bar goes: Glass draws a 1.5rem scroll edge over its tab bar, which would stay as a band.
        foreach (var (design, beyond) in new[] { ("fluent2", 0), ("material", 0), ("glass", 24) })
        {
            await OpenPreview("settings", $"?design={design}");

            await Expect(bar).ToBeInViewportAsync(new() { Ratio = 1 });
            var barTop = await TopOf(bar);
            //#if (signalR == true)
            Assert.IsLessThanOrEqualTo(barTop, await BottomOf(chatButton), $"In {design}, the AI chat's button sits above the bar.");
            //#endif

            await ScrollThePageTo(400);

            await WorkbenchTestReviewer.WaitFor(() => TopOf(bar), top => top >= Page.ViewportSize!.Height + beyond);
            //#if (signalR == true)
            // It comes down into the room the bar leaves rather than floating over it.
            await WorkbenchTestReviewer.WaitFor(() => BottomOf(chatButton), bottom => bottom > barTop);
            //#endif

            await ScrollThePageTo(0);

            await Expect(bar).ToBeInViewportAsync(new() { Ratio = 1 });
            //#if (signalR == true)
            await WorkbenchTestReviewer.WaitFor(() => BottomOf(chatButton), bottom => bottom <= barTop);
            //#endif
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task OnAPhone_PastFivePages_TheBottomBar_Should_ShowFourAndAMoreTabThatListsTheRest(WorkbenchSurface surface)
    {
        var tabs = Page.Locator(".app-bottom-bar .app-bottom-bar-tab");
        var more = Page.Locator(".app-bottom-bar").GetByRole(AriaRole.Button, new() { Name = AppStrings.MoreTab, Exact = true });
        var moreRows = Page.Locator(".app-more-list .app-more-row:visible");

        foreach (var design in new[] { "fluent2", "material", "glass", "basic" })
        {
            await OpenPreview("settings", $"?design={design}");

            var pages = (await tabs.AllTextContentsAsync()).Select(text => text.Trim()).ToArray();
            Assert.IsGreaterThan(5, pages.Length, "The template's tree has more than five pages in its bar, which this test needs.");

            await Expect(Page.Locator(".app-bottom-bar .app-bottom-bar-tab:visible")).ToHaveTextAsync(pages[..4]);
            await Expect(more).ToBeVisibleAsync();

            await Press(more);

            await Expect(moreRows).ToHaveTextAsync(pages[4..]);
        }
    }

    private Task ScrollThePageTo(int top) => Page.EvaluateAsync($"top => document.getElementById('{BitAppShell.ContainerId}').scrollTo({{ top, behavior: 'instant' }})", top);

    private static Task<double> TopOf(ILocator element) => element.EvaluateAsync<double>("element => element.getBoundingClientRect().top");

    private static Task<double> BottomOf(ILocator element) => element.EvaluateAsync<double>("element => element.getBoundingClientRect().bottom");

    // A phone's view is always narrow enough for the bottom bar, which goes away only in a wide view.
    [TestMethod, OnDesktops]
    public async Task AWideView_Should_HaveNoBottomBar(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme", "?device=desktop-1536");

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.ThemePageTitle);
        await Expect(BottomBar).Not.ToBeVisibleAsync();
    }
}
