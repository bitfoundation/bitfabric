namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>What the browser remembers of the shell, so a reload or a restart comes back to the same place: the views, the selected one, what was done on each and the open tab, and what a link with them opens.</summary>
[TestClass, TestCategory("UITest")]
public class RememberedViewsUITests : ShellPageTest
{
    private static readonly string twoViews = WorkbenchUrls.EncodePanes([new() { Device = "iphone-se" }, new() { Device = "ipad-mini", Theme = WorkbenchThemeMode.Dark }]);

    private ILocator IPhoneSE => Page.GetByRole(AriaRole.Group, new() { Name = "iPhone SE", Exact = true });

    private ILocator IPadMini => Page.GetByRole(AriaRole.Group, new() { Name = "iPad mini", Exact = true });

    private async Task ExpectTheTwoViewsWithTheIPadSelected()
    {
        await Expect(Page.Locator(".pane")).ToHaveCountAsync(2);
        await Expect(IPhoneSE).ToBeVisibleAsync();
        await Expect(IPadMini).ToHaveAttributeAsync("aria-current", "true");
        await Expect(IPhoneSE).Not.ToHaveAttributeAsync("aria-current", "true");

        var ids = await PaneIds();

        await WaitForViews();
        await Expect(View(ids[1]).Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(View(ids[0]).Locator("html")).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));
    }

    [TestMethod]
    public async Task SeveralViews_Should_ComeBackWithTheSelectedOneAfterAReloadOrWithoutThemInTheAddress()
    {
        await OpenWorkbench("theme", $"?panes={twoViews}");

        await IPadMini.Locator(".pane-header").ClickAsync();
        await Expect(IPadMini).ToHaveAttributeAsync("aria-current", "true");

        await WaitUntilSaved(Saved("SelectedPaneId", (await PaneIds())[1]));

        await Page.ReloadAsync();
        await WaitForViews();

        await ExpectTheTwoViewsWithTheIPadSelected();

        await OpenWorkbench("theme");

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?panes="));
        await ExpectTheTwoViewsWithTheIPadSelected();
    }

    [TestMethod]
    public async Task EachView_Should_RememberWhatWasDoneOnItsOwnPage()
    {
        await OpenWorkbench("assistant", $"?panes={twoViews}");

        var ids = await PaneIds();

        await AssistantPrompt(ids[0]).FillAsync("Kinderdijk");
        await AssistantPrompt(ids[1]).FillAsync("Euromast");

        await WaitUntilSaved("Kinderdijk");
        await WaitUntilSaved("Euromast");

        await Page.ReloadAsync();
        await WaitForViews();

        await Expect(AssistantPrompt(ids[0])).ToHaveValueAsync("Kinderdijk");
        await Expect(AssistantPrompt(ids[1])).ToHaveValueAsync("Euromast");

        // Reset clears only the selected view's page.
        await IPhoneSE.Locator(".pane-header").ClickAsync();
        await Page.Locator("#wb-inspector").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Reset, Exact = true }).ClickAsync();

        await Expect(AssistantPrompt(ids[0])).ToHaveValueAsync(string.Empty);
        await Expect(AssistantPrompt(ids[1])).ToHaveValueAsync("Euromast");
    }

    [TestMethod]
    public async Task TheOpenTab_Should_ComeBackAfterAReloadAndAModeShouldNot()
    {
        await OpenWorkbench("theme");

        await OpenTab(WorkbenchModes.ChecksColumn);

        await Expect(Page.Locator("#wb-tab-checks")).ToHaveAttributeAsync("aria-selected", "true");
        await WaitUntilSaved(Saved("Column", WorkbenchModes.ChecksColumn));

        await Button(WorkbenchStrings.ModeText).ClickAsync();
        await Expect(Button(WorkbenchStrings.ModeText)).ToHaveAttributeAsync("aria-pressed", "true");

        await Page.ReloadAsync();
        await WaitForViews();

        await Expect(Button(WorkbenchStrings.ModeBrowse)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page.Locator("#wb-tab-checks")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.Locator("#wb-tab-view")).ToHaveAttributeAsync("aria-selected", "false");
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task ALinkWithSeveralViewsOnAPhone_Should_ShowTheSelectedOneAndComeBackToItWithoutThemInTheAddress(WorkbenchSurface surface)
    {
        var panes = WorkbenchUrls.EncodePanes([new() { Device = "iphone-se", Theme = WorkbenchThemeMode.Dark }, new() { Device = "ipad-mini" }]);
        var view = Page.Locator("iframe[data-pane-id]").ContentFrame.Locator("html");

        await OpenWorkbench("theme", $"?panes={panes}");

        await Expect(Page.Locator("iframe[data-pane-id]")).ToHaveCountAsync(1);
        await Expect(view).ToHaveAttributeAsync("bit-theme", new Regex("dark"));

        await OpenTools();
        await Press(Tools.GetByRole(AriaRole.Button, new() { Name = "130%", Exact = true }));
        await CloseTools();

        await WaitUntilSaved("ipad-mini");

        await OpenWorkbench("theme");

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?panes="));
        await Expect(Page.Locator("iframe[data-pane-id]")).ToHaveCountAsync(1);
        await Expect(view).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(view).ToHaveAttributeAsync("style", new Regex(@"font-size:\s*130%"));
    }
}
