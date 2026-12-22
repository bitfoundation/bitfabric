namespace Bit.Fabric.WorkbenchTests.Features.Chrome;

/// <summary>The app's bottom bar in a view: what it lists, and moving between pages from it with the shell following.</summary>
[TestClass, TestCategory("UITest")]
public class BottomBarUITests : AppViewPageTest
{
    private ILocator BarLink(string name) => BottomBar.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    [TestMethod]
    public async Task TheBottomBar_Should_ListTheAppsOwnItemsOnlyAndOpenEachInTheView()
    {
        await OpenWorkbench("theme");

        // The app's bar as it ships: the Workbench adds no item of its own for the page in the view.
        var items = (await BottomBar.GetByRole(AriaRole.Link).AllTextContentsAsync()).Select(text => text.Trim()).ToArray();

        Assert.AreSequenceEqual(new[] { AppStrings.Pricing, AppStrings.Features, AppStrings.Trust }, items);

        foreach (var (name, pageKey) in new[] { (AppStrings.Pricing, "app-pricing"), (AppStrings.Features, "app-features"), (AppStrings.Trust, "app-trust") })
        {
            await Press(BarLink(name));

            await ExpectTheViewOn(pageKey);
        }
    }

    // On a phone the bar takes room from the page only at its top: it leaves the screen as the page scrolls down and is back
    // at the top, rather than covering the page all the way down.
    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task OnAPhone_TheBottomBar_Should_LeaveAsThePageScrollsDownAndComeBackAtItsTop(WorkbenchSurface surface)
    {
        var bar = Page.Locator(".app-bottom-bar");

        // A phone with a home indicator, which lifts the bar.
        await OpenPreview("settings", "?device=iphone-18-pro");

        await Expect(bar).ToBeInViewportAsync(new() { Ratio = 1 });
        Assert.IsLessThanOrEqualTo(await TopOf(bar), await BottomOf(Page.Locator(".open-panel-button")), "The AI chat's button sits above the bar.");

        await ScrollThePageTo(400);

        await Expect(bar).Not.ToBeInViewportAsync();

        await ScrollThePageTo(0);

        await Expect(bar).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    private Task ScrollThePageTo(int top) => Page.EvaluateAsync($"top => document.getElementById('{BitAppShell.ContainerId}').scrollTo({{ top, behavior: 'instant' }})", top);

    private static Task<double> TopOf(ILocator element) => element.EvaluateAsync<double>("element => element.getBoundingClientRect().top");

    private static Task<double> BottomOf(ILocator element) => element.EvaluateAsync<double>("element => element.getBoundingClientRect().bottom");
}
