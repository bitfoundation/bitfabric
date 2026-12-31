//+:cnd:noEmit
using Boilerplate.Workbench.Components.Pages.AppPages.Audit;

namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>The shell around a view: opening a page in it, the page list, the view's settings and what the address and the browser remember of them.</summary>
[TestClass, TestCategory("UITest")]
public class ShellUITests : ShellPageTest
{
    private ILocator PageList => Page.GetByRole(AriaRole.Navigation, new() { Name = WorkbenchStrings.Pages, Exact = true });

    /// <summary>Brings the side panel's page list into sight: a desktop has it beside the views, a phone opens it over them from the header.</summary>
    private async Task OpenPageList()
    {
        if (IsPhone)
        {
            await Press(Page.Locator("header.shell-header .side-toggle"));
            await Expect(PageList).ToBeVisibleAsync();
        }
    }

    private ILocator ToolsButton(string name) => Tools.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator TopBarButton(string name) => Page.Locator(".topbar").GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>A screen wide enough for the assistant page's history, which shows each data state beside the chat.</summary>
    private const string WideScreen = "?device=desktop-1536";

    /// <summary>The assistant's history: beside the chat, or on a phone, which shows the view at its own width, in the panel its Conversations button opens.</summary>
    private ILocator AssistantHistory(string paneId = "1") => View(paneId).Locator(IsPhone ? ".history-sheet" : "aside.history");

    private ILocator Conversations(string paneId = "1") => AssistantHistory(paneId).GetByText(WorkbenchStrings.AssistantHistoryWeekly);

    private ILocator HistoryPlaceholders(string paneId = "1") => AssistantHistory(paneId).Locator(".placeholder");

    private ILocator HistoryFailed(string paneId = "1") => View(paneId).GetByText(WorkbenchStrings.AssistantHistoryFailed).First;
    //#if (IsInsideProjectTemplate == true)

    private ILocator BuildingsGrid(string paneId = "1") => View(paneId).GetByRole(AriaRole.Grid, new() { Name = WorkbenchStrings.BuildingsHeading });

    private ILocator BuildingCards(string paneId = "1") => View(paneId).GetByRole(AriaRole.List, new() { Name = WorkbenchStrings.BuildingsHeading }).GetByRole(AriaRole.Listitem);

    /// <summary>How many buildings the buildings page says it shows, as its subtitle counts them.</summary>
    private async Task<int> BuildingsShown(string paneId)
    {
        var subtitle = new Regex("^" + Regex.Escape(WorkbenchStrings.BuildingsSubtitle).Replace("\\ ", " ").Replace(@"\{0}", @"([\d,]+)").Replace(@"\{1}", @"[\d,]+") + "$");
        var text = (await View(paneId).GetByText(subtitle).TextContentAsync())!.Trim();

        return int.Parse(subtitle.Match(text).Groups[1].Value.Replace(",", string.Empty), CultureInfo.InvariantCulture);
    }
    //#endif

    private async Task PickDataState(string name)
    {
        await OpenTools();
        await Press(ToolsButton(name));
        await CloseTools();
    }

    private async Task PickDevice(Regex name)
    {
        await Page.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.Device }).ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { NameRegex = name }).ClickAsync();
    }

    /// <summary>Spreads the selected view over one of Compare's choices and waits for the views it makes.</summary>
    private async Task CompareBy(string choice, int views)
    {
        var before = await PaneIds();

        await Button(WorkbenchStrings.Compare).ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = choice, Exact = true }).ClickAsync();

        // The first view keeps its id and the others are new; the page may open with as many, remembered from the one before.
        await WorkbenchTestReviewer.WaitFor(PaneIds, ids => ids.Length == views && ids.Skip(1).Intersect(before).Any() is false);
        await WaitForViews();
    }

    [TestMethod]
    public async Task APageTheWorkbenchLacks_Should_SaySoWithAWayBack()
    {
        await Page.GotoAsync(new Uri(Server.Address, "pages/missing").ToString());

        var back = Page.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.BackToHome });

        await Expect(Page.GetByText(WorkbenchStrings.PageNotFound)).ToBeVisibleAsync();

        // A press lands only once the page is alive, which draws this link anew.
        await back.Locator("xpath=self::*[@*[starts-with(name(), '_bl_')]]").WaitForAsync();

        await Press(back);

        await Expect(Page.Locator("a.page-card").First).ToBeVisibleAsync();
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task ThePageList_Should_OpenAnotherPageOnTheSameViews(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme", "?theme=dark&device=ipad-mini");

        await OpenPageList();
        await Press(PageList.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.AssistantTitle }));

        await Expect(Page).ToHaveURLAsync(new Regex(@"/pages/assistant\?theme=dark&device=ipad-mini$"));
        await WaitForViews();
        await Expect(View().GetByText(WorkbenchStrings.AssistantWelcomeTitle)).ToBeVisibleAsync();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(Page).ToHaveTitleAsync(new Regex(Regex.Escape(WorkbenchStrings.AssistantTitle)));

        if (IsPhone)
        {
            // Following a link closes the panel it was opened over the page from.
            await Expect(PageList).ToBeHiddenAsync();
        }
        else
        {
            await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "iPad mini" })).ToBeVisibleAsync();
        }

        await Page.GoBackAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/theme"));
        await WaitForViews();
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ThePageListAndTheSideColumn_Should_FoldAwayAndStayFoldedAfterAReload()
    {
        await OpenWorkbench("theme");

        var pages = Button(WorkbenchStrings.Pages);
        var tools = Button(WorkbenchStrings.Tools);

        await Expect(pages).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Page.Locator(".navigator-column")).ToBeVisibleAsync();

        await pages.ClickAsync();
        await tools.ClickAsync();

        await Expect(Page.Locator(".workbench.nav-collapsed.inspector-collapsed")).ToBeVisibleAsync();
        await Expect(pages).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(tools).ToHaveAttributeAsync("aria-expanded", "false");

        await Page.ReloadAsync();
        await WaitForViews();

        await Expect(Page.Locator(".workbench.nav-collapsed.inspector-collapsed")).ToBeVisibleAsync();
        await Expect(pages).ToHaveAttributeAsync("aria-expanded", "false");

        await tools.ClickAsync();

        await Expect(Page.Locator(".workbench.nav-collapsed:not(.inspector-collapsed)")).ToBeVisibleAsync();
        await Expect(Button(WorkbenchStrings.Pages)).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task EveryDataState_Should_ReachTheView(WorkbenchSurface surface)
    {
        await OpenWorkbench("assistant", WideScreen);

        if (IsPhone)
        {
            await Press(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantConversations, Exact = true }));
            await WaitUntilSaved("""IsHistoryOpen\":true""");
        }

        await PickDataState(WorkbenchStrings.DataEmpty);

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?data=empty&device=desktop-1536$"));
        await Expect(AssistantHistory().GetByText(WorkbenchStrings.AssistantNoHistory)).ToBeVisibleAsync();

        await Page.ReloadAsync();
        await WaitForViews();

        await Expect(AssistantHistory().GetByText(WorkbenchStrings.AssistantNoHistory)).ToBeVisibleAsync();

        await PickDataState(WorkbenchStrings.DataError);

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?data=error&device=desktop-1536$"));
        await Expect(HistoryFailed()).ToBeVisibleAsync();

        await PickDataState(WorkbenchStrings.DataLoading);

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?data=loading&device=desktop-1536$"));
        await WaitForViews();
        await Expect(View().GetByText(WorkbenchStrings.AssistantHistoryFailed)).ToHaveCountAsync(0);
        await Expect(HistoryPlaceholders()).ToBeVisibleAsync();
        await Expect(Conversations()).ToHaveCountAsync(0);

        await PickDataState(WorkbenchStrings.DataSlow);

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?data=slow&device=desktop-1536$"));
        await Expect(Conversations().First).ToBeVisibleAsync();
        await Expect(HistoryPlaceholders()).ToHaveCountAsync(0);

        // Mixed gives each of the page's sources a state of its own, so its one source fails.
        await PickDataState(WorkbenchStrings.DataMixed);

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?data=mixed&device=desktop-1536$"));
        await WaitForViews();
        await Expect(HistoryFailed()).ToBeVisibleAsync();

        await PickDataState(WorkbenchStrings.DataLive);

        await Expect(Page).ToHaveURLAsync(new Regex(@"/pages/assistant\?device=desktop-1536$"));
        await WaitForViews();
        await Expect(Conversations().First).ToBeVisibleAsync();
        await Expect(HistoryPlaceholders()).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheAppsNavigationSwitch_Should_TakeTheChromeAwayFromTheView()
    {
        await OpenWorkbench("theme");

        await Expect(View().Locator(".persona").First).ToBeVisibleAsync();

        await Tools.GetByRole(AriaRole.Switch, new() { Name = WorkbenchStrings.AppChrome }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?chrome=false$"));
        await WaitForViews();
        await Expect(View().Locator(".persona")).ToHaveCountAsync(0);
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 1 })).ToBeVisibleAsync();
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task AStoreBackground_Should_ComposeTheViewWithItsCaptionAndComeBackTheSameAfterBeingSwitchedOff(WorkbenchSurface surface)
    {
        var caption = $"Sell faster {Guid.NewGuid():N}"[..20];
        var background = Tools.GetByRole(AriaRole.Switch, new() { Name = WorkbenchStrings.Backdrop });
        var ocean = Tools.GetByRole(AriaRole.Radio, new() { Name = WorkbenchStrings.BackdropOcean, Exact = true });

        await OpenWorkbench("theme");

        await OpenTools();
        await Press(background);
        await Press(ocean);
        await Tools.GetByLabel(WorkbenchStrings.Caption, new() { Exact = true }).FillAsync(caption);
        await Tools.GetByLabel(WorkbenchStrings.Caption, new() { Exact = true }).BlurAsync();
        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex("backdrop=ocean"));
        await Expect(Page).ToHaveURLAsync(new Regex("caption="));
        await WaitForViews();

        var composition = View().Locator(".composition.ocean");

        await Expect(composition).ToBeVisibleAsync();
        await Expect(composition.Locator(".caption")).ToHaveTextAsync(caption);
        await Expect(View().FrameLocator("iframe.screen-frame").GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First).ToBeVisibleAsync();

        // Scaled to fit, on a phone too, instead of running off the screen.
        var box = await Page.Locator("iframe[data-pane-id='1']").BoundingBoxAsync();
        var viewport = Page.ViewportSize!;

        Assert.IsGreaterThanOrEqualTo(0, box!.X);
        Assert.IsLessThanOrEqualTo(viewport.Width, box.X + box.Width);
        Assert.IsLessThanOrEqualTo(viewport.Height, box.Y + box.Height);

        await OpenTools();
        await Press(background);
        await CloseTools();

        await Expect(Page).Not.ToHaveURLAsync(new Regex("backdrop="));
        await WaitForViews();
        await Expect(View().Locator(".composition")).ToHaveCountAsync(0);
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First).ToBeVisibleAsync();

        // It outlives the tools, which a phone has just closed and a desktop swaps for another tab.
        if (IsPhone is false)
        {
            await OpenTab(WorkbenchModes.ChecksColumn);
            await OpenTab(WorkbenchModes.ViewColumn);
        }

        await OpenTools();
        await Expect(ocean).ToHaveCountAsync(0);
        await Press(background);
        await Expect(ocean).ToHaveAttributeAsync("aria-checked", "true");
        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex("backdrop=ocean"));
        await WaitForViews();
        await Expect(View().Locator(".composition.ocean")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Reset_Should_PutTheViewAndWhatWasDoneOnItBack()
    {
        await OpenWorkbench("assistant", "?theme=dark&data=mixed&device=ipad-mini");

        await Expect(HistoryFailed()).ToBeVisibleAsync();

        await Press(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantRetry, Exact = true }));
        await AssistantPrompt().FillAsync("Kinderdijk");

        await WaitUntilSaved("Kinderdijk");

        await ToolsButton(WorkbenchStrings.Reset).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"/pages/assistant\?device=ipad-mini$"));
        await WaitForViews();
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(View().GetByText(WorkbenchStrings.AssistantHistoryFailed)).ToHaveCountAsync(0);
        await Expect(AssistantPrompt()).ToHaveValueAsync(string.Empty);
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "iPad mini", Exact = true })).ToBeVisibleAsync();

        // It stays cleared, as the browser no longer holds it.
        await WorkbenchTestReviewer.WaitFor(SavedState, saved => saved.Contains("Kinderdijk", StringComparison.Ordinal) is false);

        await Page.ReloadAsync();
        await WaitForViews();

        await Expect(View().GetByText(WorkbenchStrings.AssistantWelcomeTitle)).ToBeVisibleAsync();
        await Expect(AssistantPrompt()).ToHaveValueAsync(string.Empty);

        // With no setting left to put back, it still clears what was done on the page.
        await AssistantPrompt().FillAsync("Kinderdijk");
        await WaitUntilSaved("Kinderdijk");

        await ToolsButton(WorkbenchStrings.Reset).ClickAsync();

        await Expect(AssistantPrompt()).ToHaveValueAsync(string.Empty);
        await Expect(Page).ToHaveURLAsync(new Regex(@"/pages/assistant\?device=ipad-mini$"));
    }

    [TestMethod]
    public async Task Reset_Should_KeepACustomSizeAndARotation()
    {
        await OpenWorkbench("theme", "?theme=dark&device=custom&size=600x500");

        await ExpectViewSize(600, 500);

        await ToolsButton(WorkbenchStrings.Reset).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?device=custom&size=600x500$"));
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await ExpectViewSize(600, 500);

        await OpenWorkbench("theme", "?theme=dark&device=iphone-se&rotated=true");

        await ToolsButton(WorkbenchStrings.Reset).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?device=iphone-se&rotated=true$"));
        await ExpectViewSize(667, 375);
    }

    [TestMethod]
    public async Task TheShellsMenus_Should_TakeTheProjectsDesignSystemsClasses()
    {
        IBitComponentParams[] parameters = [.. AppDesignSystems.Current.CreateParameters(), .. WorkbenchComponentLooks.Of(AppDesignSystems.Current)];
        var menuCallout = parameters.OfType<BitMenuButtonParams>().SingleOrDefault()?.Classes?.Callout;
        var dropdownCallout = parameters.OfType<BitDropdownParams>().SingleOrDefault()?.Classes?.Callout;

        if (menuCallout is null || dropdownCallout is null) Assert.Inconclusive($"{AppDesignSystems.Current.Name} gives a menu's and a dropdown's callout no classes.");

        await OpenWorkbench("theme");

        // Its tokens reach the shell through the html's data-design-system, so its classes must too: Glass's tokens make a
        // callout transparent for the glass its class draws.
        await Page.Locator(".section-switcher").First.ClickAsync();
        await Expect(Page.Locator($".section-switcher-callout.{menuCallout.Split(' ')[0]}")).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");

        await Page.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.Device }).ClickAsync();
        await Expect(Page.Locator($".{dropdownCallout.Split(' ')[0]}").Filter(new() { Has = Page.GetByRole(AriaRole.Option).First })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AStoreSize_Should_ShowThatStoresRulesAndGiveTheViewItsSize()
    {
        await OpenWorkbench("theme");

        var googlePlay = Tools.GetByText(WorkbenchStrings.StoreRuleGooglePlay);

        await Expect(googlePlay).ToHaveCountAsync(0);

        await PickDevice(new Regex("^Google Play .* 1080×1920$"));

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?device=store-play-phone$"));
        await Expect(googlePlay).ToBeVisibleAsync();
        await ExpectViewSize(360, 640);

        // A device that isn't a store's takes the rules away.
        await PickDevice(new Regex("^Galaxy S26 ·"));

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?device=galaxy-s26$"));
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Galaxy S26", Exact = true })).ToBeVisibleAsync();
        await Expect(googlePlay).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ACustomSize_Should_BeTypedAndReachTheView()
    {
        await OpenWorkbench("theme");

        await Page.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.Device }).ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = WorkbenchStrings.CustomSize }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("device=custom"));

        await Page.GetByLabel(WorkbenchStrings.Width, new() { Exact = true }).FillAsync("700");
        await Page.GetByLabel(WorkbenchStrings.Width, new() { Exact = true }).BlurAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"size=700x\d+"));

        await Page.GetByLabel(WorkbenchStrings.Height, new() { Exact = true }).FillAsync("500");
        await Page.GetByLabel(WorkbenchStrings.Height, new() { Exact = true }).BlurAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"size=700x500$"));
        await ExpectViewSize(700, 500);
    }

    [TestMethod]
    public async Task DraggingAViewsCornerOrEdge_Should_ResizeIt()
    {
        await OpenWorkbench("theme", "?device=custom&size=600x500");

        await ExpectViewSize(600, 500);

        await DragBy(Page.Locator(".resize-handle.resize-xy"), -100, -80);

        await Expect(Page).ToHaveURLAsync(new Regex(@"device=custom&size=500x420$"));
        await ExpectViewSize(500, 420);

        // An edge changes only its own side.
        await DragBy(Page.Locator(".resize-handle.resize-x"), 120, 40);

        await Expect(Page).ToHaveURLAsync(new Regex(@"size=620x420$"));
        await ExpectViewSize(620, 420);

        await DragBy(Page.Locator(".resize-handle.resize-y"), 30, -60);

        await Expect(Page).ToHaveURLAsync(new Regex(@"size=620x360$"));
        await ExpectViewSize(620, 360);

        // A device dragged turns into a custom size.
        await OpenWorkbench("theme", "?device=iphone-se");

        await ExpectViewSize(375, 667);

        await DragBy(Page.Locator(".resize-handle.resize-x"), 50, 0);

        await Expect(Page).ToHaveURLAsync(new Regex(@"device=custom&size=425x667$"));
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = WorkbenchStrings.CustomSize, Exact = true })).ToBeVisibleAsync();
        await ExpectViewSize(425, 667);
    }

    [TestMethod]
    public async Task RotatingAView_Should_TurnItsSize()
    {
        await OpenWorkbench("theme", "?device=iphone-se");

        await ExpectViewSize(375, 667);

        await Button(WorkbenchStrings.Rotate).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("rotated=true"));
        await Expect(Button(WorkbenchStrings.Landscape)).ToHaveAttributeAsync("aria-pressed", "true");
        await ExpectViewSize(667, 375);

        await Button(WorkbenchStrings.Portrait).ClickAsync();

        await ExpectViewSize(375, 667);
    }

    [TestMethod]
    public async Task TheDeviceFrameSwitch_Should_TakeTheFrameAwayFromTheView()
    {
        await OpenWorkbench("theme", "?device=iphone-se");

        await Expect(Page.Locator(".device.framed")).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Switch, new() { Name = WorkbenchStrings.DeviceFrame }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("frame=false"));
        await Expect(Page.Locator(".device.bare")).ToBeVisibleAsync();
        await Expect(Page.Locator(".device.framed")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AZoom_Should_ScaleTheViewAndComeBackAfterAReload()
    {
        await OpenWorkbench("theme", "?device=iphone-se");

        await ExpectShownWidth(375);

        await Button("0.5").ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("zoom=0.5"));
        await ExpectShownWidth(187.5);
        await ExpectViewSize(375, 667);

        await WaitUntilSaved(Saved("Zoom", "0.5"));

        await OpenWorkbench("theme");

        await Expect(Page).ToHaveURLAsync(new Regex("device=iphone-se&zoom=0.5$"));
        await Expect(Button("0.5")).ToHaveAttributeAsync("aria-pressed", "true");
        await ExpectShownWidth(187.5);

        await Button(WorkbenchStrings.ZoomFit).ClickAsync();

        await Expect(Page).Not.ToHaveURLAsync(new Regex("zoom="));
        await ExpectShownWidth(375);
        await ExpectViewSize(375, 667);
    }

    private async Task ExpectShownWidth(double width)
    {
        var shown = 0d;

        try
        {
            await WorkbenchTestReviewer.WaitFor(async () => shown = (await Page.Locator("iframe[data-pane-id='1']").BoundingBoxAsync())!.Width, read => Math.Abs(read - width) < 1);
        }
        catch (TimeoutException)
        {
            Assert.AreEqual(width, shown, 1);
        }
    }

    [TestMethod]
    public async Task AddingAndRemovingViews_Should_ChangeTheCanvas()
    {
        await OpenWorkbench("theme");

        await Button(WorkbenchStrings.AddView).ClickAsync();
        await WaitForViews();

        await Expect(Page.Locator(".pane")).ToHaveCountAsync(2);
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?panes="));

        await Page.Locator(".pane").Last.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.RemoveView }).ClickAsync();

        await Expect(Page.Locator(".pane")).ToHaveCountAsync(1);
        await Expect(Button(WorkbenchStrings.RemoveView)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheKeyboardOrAPressInAView_Should_SelectIt()
    {
        // The first view opens on the theme page's Buttons tab, where its icon button is.
        await OpenWorkbench("theme", $"?panes={WorkbenchUrls.EncodePanes([new() { Device = "iphone-se", Switches = "section=buttons" }, new() { Device = "ipad-mini" }])}");

        var first = Page.GetByRole(AriaRole.Group, new() { Name = "iPhone SE" });
        var second = Page.GetByRole(AriaRole.Group, new() { Name = "iPad mini" });
        var ids = await PaneIds();

        await Expect(first).ToHaveAttributeAsync("aria-current", "true");

        await second.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Rotate }).FocusAsync();

        await Expect(second).ToHaveAttributeAsync("aria-current", "true");
        await Expect(first).Not.ToHaveAttributeAsync("aria-current", "true");

        // The keyboard going back into the page of the view before it.
        await Page.Keyboard.PressAsync("Shift+Tab");

        await Expect(first).ToHaveAttributeAsync("aria-current", "true");
        await Expect(second).Not.ToHaveAttributeAsync("aria-current", "true");

        // A press on a view's page.
        await View(ids[1]).Locator(".theme-header").ClickAsync();

        await Expect(second).ToHaveAttributeAsync("aria-current", "true");
        await Expect(first).Not.ToHaveAttributeAsync("aria-current", "true");

        // A page moving the focus by itself selects nothing.
        await View(ids[0]).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeIconButton }).First.FocusAsync();

        // The tools change the selected view.
        await Page.Locator("#wb-inspector").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Landscape, Exact = true }).ClickAsync();

        await ExpectViewSize(1133, 744, ids[1]);
        await ExpectViewSize(375, 667, ids[0]);
    }

    [TestMethod]
    public async Task Compare_Should_SpreadTheViewOverDevicesThemesLanguagesAndSignInStates()
    {
        await OpenWorkbench("theme");

        await CompareBy(WorkbenchStrings.CompareDevices, 3);

        var devices = await Page.Locator(".pane").EvaluateAllAsync<string[]>("panes => panes.map(pane => pane.getAttribute('aria-label'))");

        Assert.AreSequenceEqual(new[] { DeviceKind.Phone, DeviceKind.Tablet, DeviceKind.Desktop }, devices.Select(name => DevicePresets.All.First(device => device.Name == name).Kind).ToArray(), SequenceOrder.InAnyOrder);

        await CompareBy(WorkbenchStrings.CompareThemes, 2);

        var themes = await PaneIds();

        await Expect(View(themes[0]).Locator("html")).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(View(themes[1]).Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));

        await CompareBy(WorkbenchStrings.CompareLanguages, 3);

        var languages = await PaneIds();

        await Expect(View(languages[0]).Locator("html")).Not.ToHaveAttributeAsync("dir", "rtl");
        await Expect(View(languages[1]).Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(View(languages[2]).Locator("html")).Not.ToHaveAttributeAsync("lang", new Regex("^en"));

        await CompareBy(WorkbenchStrings.CompareSignIn, 3);

        // As many views as the languages had, so the new ones are told apart by the ids only the new ones get.
        await Expect(Page.Locator($"iframe[data-pane-id='{languages[2]}']")).ToHaveCountAsync(0);
        await WaitForViews();

        var accounts = await PaneIds();

        await Expect(View(accounts[0]).GetByRole(AriaRole.Button, new() { Name = AppStrings.AccountMenuTitle }).First).ToBeVisibleAsync();
        await Expect(View(accounts[1]).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.DemoUserYas }).First).ToBeVisibleAsync();

        await CompareBy(WorkbenchStrings.CompareSingle, 1);
    }

    [TestMethod]
    public async Task Compare_Should_ShowEveryDataStateDesignOptionAndSwitchValueSideBySide()
    {
        await OpenWorkbench("assistant", WideScreen);

        await CompareBy(WorkbenchStrings.CompareStates, 4);

        var states = await PaneIds();

        await Expect(Conversations(states[0]).First).ToBeVisibleAsync();
        await Expect(HistoryPlaceholders(states[1])).ToBeVisibleAsync();
        await Expect(Conversations(states[1])).ToHaveCountAsync(0);
        await Expect(AssistantHistory(states[2]).GetByText(WorkbenchStrings.AssistantNoHistory)).ToBeVisibleAsync();
        await Expect(HistoryFailed(states[3])).ToBeVisibleAsync();

        await OpenWorkbench(ActivityLogHost.PageKey);

        await CompareBy(WorkbenchStrings.ActivityLogRow, 2);

        var rows = await PaneIds();

        await Expect(View(rows[0]).GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Expect(View(rows[1]).GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        //#if (IsInsideProjectTemplate == true)

        // Only the buildings sample has design options.
        await OpenWorkbench("buildings");

        await CompareBy(WorkbenchStrings.CompareVariants, 2);

        var options = await PaneIds();

        await Expect(BuildingsGrid(options[0])).ToBeVisibleAsync();
        await Expect(BuildingCards(options[0])).ToHaveCountAsync(0);
        await Expect(BuildingCards(options[1]).First).ToBeVisibleAsync();
        await Expect(BuildingsGrid(options[1])).ToHaveCountAsync(0);

        await CompareBy(WorkbenchStrings.BuildingsSwitchAmount, 3);

        var amounts = await PaneIds();
        var normal = await BuildingsShown(amounts[0]);

        Assert.IsLessThan(normal, await BuildingsShown(amounts[1]), "Few shows fewer.");
        Assert.IsGreaterThan(normal, await BuildingsShown(amounts[2]), "Many shows more.");
        //#endif
    }

    [TestMethod]
    public async Task ABreakpoint_Should_GiveThePageTheLayoutOfThatWidth()
    {
        await OpenWorkbench("theme", "?device=desktop-1536");

        var breakpoints = Page.GetByRole(AriaRole.Group, new() { Name = WorkbenchStrings.Breakpoints }).GetByRole(AriaRole.Button);
        var bottomBar = View().Locator(".app-bottom-bar");
        var menuButton = View().GetByRole(AriaRole.Button, new() { Name = AppStrings.OpenNavigationMenuTitle, Exact = true });

        await ExpectViewSize(1536, 864);
        await Expect(bottomBar).ToBeHiddenAsync();
        await Expect(menuButton).ToBeHiddenAsync();

        await breakpoints.First.ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"device=custom&size=375x864$"));
        await ExpectViewSize(375, 864);
        await Expect(bottomBar).ToBeVisibleAsync();
        await Expect(menuButton).ToBeVisibleAsync();

        await breakpoints.Last.ClickAsync();

        await Expect(Page).Not.ToHaveURLAsync(new Regex(@"size=375x864"));
        await WaitForViews();
        await Expect(bottomBar).ToBeHiddenAsync();
        await Expect(menuButton).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task CopyLink_Should_PutAnAddressThatOpensTheSameViewsOnTheClipboard()
    {
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);

        await OpenWorkbench("theme", "?theme=dark");

        await Button(WorkbenchStrings.CopyLink).ClickAsync();

        await WorkbenchTestReviewer.WaitFor(() => Page.EvaluateAsync<string>("() => navigator.clipboard.readText()"), text => text.EndsWith("/pages/theme?theme=dark", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task CopyLink_Should_SaySoWhenTheBrowserRefuses()
    {
        await Context.AddInitScriptAsync("navigator.clipboard.writeText = () => Promise.reject(new Error('Refused'))");

        await OpenWorkbench("theme");

        await Button(WorkbenchStrings.CopyLink).ClickAsync();

        await Expect(Page.GetByText(WorkbenchStrings.CopyFailed).First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task OpenInANewTab_Should_ShowThePageAloneInTheViewsSettings()
    {
        await OpenWorkbench("theme", "?theme=dark");

        var popup = await Page.RunAndWaitForPopupAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.OpenInNewTab }).Or(Button(WorkbenchStrings.OpenInNewTab)).First.ClickAsync());

        await Expect(popup).ToHaveURLAsync(new Regex(@"/preview/theme\?theme=dark"));
        await Expect(popup.Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
    }

    [TestMethod]
    public async Task APageAlone_Should_TakeItsSettingsFromItsAddress()
    {
        await OpenPreview("assistant", "?theme=dark&culture=fa-IR&data=loading");

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = InCulture("fa-IR", nameof(WorkbenchStrings.AssistantNewChat)) }).First).ToBeVisibleAsync();
        await Expect(Page.Locator("aside.history .placeholder")).ToBeVisibleAsync();
        await Expect(Page.GetByText(InCulture("fa-IR", nameof(WorkbenchStrings.AssistantHistoryWeekly)))).ToHaveCountAsync(0);
        await Expect(Page.Locator(".workbench")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task APageAlone_Should_ChangeItsOwnLanguageAndTheme()
    {
        await OpenPreview("theme");

        await Press(Page.Locator(".persona").First);
        await Press(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Light, Exact = true }).Locator("visible=true"));

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(Page).ToHaveURLAsync(new Regex("theme=dark"));

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Language, Exact = true }).Locator("visible=true"));
        await Press(Page.GetByText("فارسی", new() { Exact = true }).Locator("visible=true"));

        await Expect(Page).ToHaveURLAsync(new Regex("culture=fa-IR"));
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task TheSideColumnsTabs_Should_MoveWithTheArrowKeysTheOtherWayInRightToLeft()
    {
        await OpenWorkbench("theme");

        await Page.Locator("#wb-tab-view").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");

        await Expect(Page.Locator("#wb-tab-review")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.Locator("#wb-tab-review")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("End");

        await Expect(Page.Locator("#wb-tab-checks")).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("ArrowRight");

        await Expect(Page.Locator("#wb-tab-view")).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("Home");
        await Page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Page.Locator("#wb-tab-checks")).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("Home");

        await Press(TopBarButton(WorkbenchStrings.WorkbenchLanguage));
        await Press(Page.GetByRole(AriaRole.Menuitemradio, new() { Name = "فارسی", Exact = true }));

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await WaitForViews();

        await Page.Locator("#wb-tab-view").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Page.Locator("#wb-tab-review")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.Locator("#wb-tab-review")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("ArrowRight");

        await Expect(Page.Locator("#wb-tab-view")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.Locator("#wb-tab-view")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("ArrowRight");

        await Expect(Page.Locator("#wb-tab-checks")).ToHaveAttributeAsync("aria-selected", "true");
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task OnAPhone_Should_ShowThePageUnderTheHeaderWithAButtonForTheTools(WorkbenchSurface surface)
    {
        // A link with a device, as a desktop shares it, still fills the phone's screen.
        await OpenWorkbench("theme", "?device=ipad-mini");

        // The same header as every section's, then the page on the rest of the screen.
        var header = await Page.Locator("header.shell-header").BoundingBoxAsync();
        var box = await Page.Locator("iframe[data-pane-id='1']").BoundingBoxAsync();
        var height = (int)Math.Round(Page.ViewportSize!.Height - header!.Height);

        Assert.AreEqual(0, header.Y);
        Assert.AreEqual(0, box!.X);
        Assert.AreEqual(header.Height, box.Y, 0.5);
        Assert.AreEqual(Page.ViewportSize.Width, box.Width);
        Assert.AreEqual(height, box.Height, 0.5);

        await ExpectViewSize(Page.ViewportSize.Width, height);
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First).ToBeVisibleAsync();
        await Expect(Page.Locator(".workbench")).ToHaveCountAsync(0);
        await Expect(Page.Locator(".pane-header")).ToHaveCountAsync(0);
        await Expect(Page.Locator(".device.framed")).ToHaveCountAsync(0);
        await Expect(View().Locator(".status-bar")).ToHaveCountAsync(0);

        // The phone's own finger touches the page, not one made up for a mouse.
        await Expect(View().Locator("body")).Not.ToHaveClassAsync(new Regex("wb-touch"));

        await OpenTools();

        await Expect(Tools.GetByText(WorkbenchStrings.DataStateHint)).ToBeVisibleAsync();
        await Expect(Tools.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.Device })).ToHaveCountAsync(0);

        await Expect(Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.PinComment })).ToBeVisibleAsync();

        await CloseTools();

        // A change keeps the device in the address, for whoever opens it on a desktop.
        await Press(View().Locator(".persona").First);
        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Light, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex(@"theme=dark&device=ipad-mini$"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task TurningAPhoneSideways_Should_GiveItTheWideShellAndBack(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme", "?theme=dark");

        await Page.SetViewportSizeAsync(915, 412);

        await Expect(Page.Locator(".workbench")).ToBeVisibleAsync();
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));

        await Page.SetViewportSizeAsync(412, 915);

        await Expect(Page.Locator(".phone-layout")).ToBeVisibleAsync();
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task ThePinBanner_Should_HoldItsTextOnAPhone(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme");

        await Press(Page.Locator(".shell-header").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.PinComment }));

        var banner = Page.Locator(".pick-banner");

        await Expect(banner).ToBeVisibleAsync();

        var box = await banner.BoundingBoxAsync();
        var text = await banner.Locator("span").First.BoundingBoxAsync();

        Assert.IsLessThanOrEqualTo(box!.Y + box.Height, text!.Y + text.Height);
        Assert.IsGreaterThanOrEqualTo(box.Y, text.Y);
        Assert.IsLessThanOrEqualTo(Page.ViewportSize!.Width, box.X + box.Width);
        Assert.IsGreaterThan(Page.ViewportSize.Width / 2, box.Width);
    }

    [TestMethod]
    public async Task AMouseInAHandheldView_Should_PressOnAClickAndScrollOnADrag()
    {
        await OpenWorkbench("theme", "?sw-section=surfaces");

        var showMore = View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeSurfacesShowMore, Exact = true });
        var showLess = View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeSurfacesShowLess, Exact = true });

        await showMore.ClickAsync();

        await Expect(showLess).ToBeVisibleAsync();

        var scroll = await ViewScroll();

        // A hand that moves a little on the way isn't a drag.
        await DragBy(showLess, 3, 2);

        await Expect(showMore).ToBeVisibleAsync();
        Assert.AreEqual(scroll, await ViewScroll());

        await View().Locator("body").EvaluateAsync("body => { window.__presses = 0; body.addEventListener('click', () => window.__presses++); }");

        await DragBy(showMore, 0, -150);

        await WorkbenchTestReviewer.WaitFor(ViewScroll, scrolled => scrolled > scroll + 50);

        Assert.AreEqual(0, await View().Locator("body").EvaluateAsync<int>("() => window.__presses"));
        await Expect(showMore).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AMouseDragInADesktopSizedView_Should_NotScrollIt()
    {
        await OpenWorkbench("theme", "?device=desktop-1536");

        await DragBy(Page.Locator("iframe[data-pane-id='1']"), 0, -200);

        Assert.AreEqual(0, await ViewScroll());
    }

    private Task<double> ViewScroll() => View().Locator("html").EvaluateAsync<double>("html => [html, ...html.querySelectorAll('*')].reduce((sum, element) => sum + element.scrollTop, 0)");

    [TestMethod, OnADesktopAndAPhone]
    public async Task OpeningAPage_Should_LoadItsViewOnce(WorkbenchSurface surface)
    {
        List<string> loads = [];

        Page.Request += (_, request) =>
        {
            if (request.IsNavigationRequest && request.Url.Contains("/preview/", StringComparison.Ordinal))
            {
                loads.Add(request.Url);
            }
        };

        await OpenWorkbench("theme");

        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First).ToBeVisibleAsync();

        Assert.HasCount(1, loads, string.Join(Environment.NewLine, loads));
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task ThePagesConsole_Should_StayFreeOfErrorsWhileItsSettingsChange(WorkbenchSurface surface)
    {
        List<string> errors = [];

        // The internet is blocked in these tests, so a failed request is only an error when the Workbench itself refuses it. Hot reload's settings come from dotnet watch, which doesn't run here.
        Page.Response += (_, response) =>
        {
            if (response.Status >= 400 && response.Url.Contains("hot-reload-settings", StringComparison.Ordinal) is false)
            {
                errors.Add($"{response.Status} {response.Url}");
            }
        };
        Page.PageError += (_, error) => errors.Add(error);

        await OpenWorkbench("theme");

        await OpenTools();
        await Press(Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeDark, Exact = true }));
        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?theme=dark$"));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(Page.Locator("html")).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));

        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
    }
}
