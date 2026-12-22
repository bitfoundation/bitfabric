namespace Boilerplate.WorkbenchTests.Features.Boards;

/// <summary>
/// The boards an agent builds instead of a long answer in the chat, through the three that ship as examples: the section's own
/// board lists them with the project's guide boards, each opens on its own address with every board in the side panel, whose search reads what they
/// say, what the reader changes on one works without the page jumping, a block of any height shows its content once it
/// scrolls into view, even while the Workbench is disconnected, a flow of live screens joined by labeled arrows shows them one at a time and goes full screen, a board
/// reads in its own language whatever the Workbench's, and the home page leads to them.
/// </summary>
[TestClass, TestCategory("UITest")]
public class BoardsUITests : WorkbenchPageTest
{
    private ILocator Summary => Page.Locator(".calculator-summary");

    // Waits for the page to answer clicks, which a prerendered page doesn't yet.
    private async Task OpenBoards(string path = "")
    {
        await Page.GotoAsync(new Uri(Server.Address, $"boards{path}").ToString());
        await WaitUntilInteractive();
    }

    private Task UseCulture(string culture) =>
        Context.AddCookiesAsync([new() { Name = ".AspNetCore.Culture", Value = $"c={culture}|uic={culture}", Url = Server.Address.ToString() }]);

    /// <summary>A kind of board on the section's own board, by its title.</summary>
    private ILocator Kind(string title) => Page.Locator("article.board section.block").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = title, Level = 2 }) });

    /// <summary>The side panel's list of boards.</summary>
    private ILocator SideList => Page.GetByRole(AriaRole.Navigation, new() { Name = WorkbenchStrings.Boards, Exact = true });

    /// <summary>The add-building board's flow, its bar and a screen's live page, by the screen's id.</summary>
    private ILocator Flow => Page.Locator(".board-flow");

    private ILocator FlowBar => Flow.Locator(".flow-bar");

    private IFrameLocator Screen(string screenId) => Page.FrameLocator($"iframe[data-screen-id='{screenId}']");

    /// <summary>The guides' first board, on who they are for, and a guide board per topic; the semantic search one only with the options it's about.</summary>
    private static int Guides => WorkbenchBoardCatalog.Boards.Count(board => board.Kind is WorkbenchBoardKind.Guide);

    private static string PaymentsTitle => WorkbenchStrings.ResourceManager.GetString(WorkbenchBoardCatalog.Find("payments")!.TitleKey, CultureInfo.InvariantCulture)!;

    private ILocator FlowButton(string name) => FlowBar.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    [TestMethod]
    public async Task TheBoards_Should_ListEveryBoardAndOpenOne()
    {
        await OpenBoards();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.Boards, Level = 1, Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("a.board-card")).ToHaveCountAsync(WorkbenchBoardCatalog.Boards.Count);

        await Press(Kind(WorkbenchStrings.BoardKindHowItWorks).Locator("a.board-card[href='/boards/deploy']"));

        await Expect(Page).ToHaveURLAsync(new Regex("/boards/deploy$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.DeployBoardTitle, Level = 1, Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheGuides_Should_StartWithWhoTheyAreFor_WhichListsTheOthers()
    {
        await OpenBoards();

        var guides = Kind(WorkbenchStrings.BoardKindGuide);

        await Expect(guides.Locator("a.board-card")).ToHaveCountAsync(Guides);
        await Expect(guides.Locator("a.board-card").First).ToHaveAttributeAsync("href", "/boards/docs-start");

        await Press(guides.Locator("a.board-card[href='/boards/docs-start']"));

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.DocsStartBoardTitle, Level = 1, Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("ol.guides a.guide")).ToHaveCountAsync(Guides - 1);
    }

    [TestMethod]
    public async Task AnOpenBoard_Should_ListTheOthersToSwitchTo()
    {
        await OpenBoards("/deploy");

        await Expect(SideList).ToContainTextAsync(WorkbenchStrings.BoardKindHowItWorks);
        await Expect(SideList).ToContainTextAsync(WorkbenchStrings.BoardKindComparison);
        await Expect(SideList.Locator("[aria-current='page']")).ToHaveAttributeAsync("href", "/boards/deploy");

        await Press(SideList.Locator("a[href='/boards/payments']"));

        await Expect(Page).ToHaveURLAsync(new Regex("/boards/payments$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = PaymentsTitle, Level = 1, Exact = true })).ToBeVisibleAsync();
        await Expect(SideList.Locator("[aria-current='page']")).ToHaveAttributeAsync("href", "/boards/payments");
    }

    // A phone keeps the list of boards folded behind the header's button.
    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task APhone_Should_OpenTheListOfBoardsOverTheBoardFromTheHeader(WorkbenchSurface surface)
    {
        await OpenBoards("/deploy");

        await Expect(SideList).ToBeHiddenAsync();

        await Press(Page.Locator("header.shell-header .side-toggle"));

        await Expect(SideList).ToBeVisibleAsync();

        await Press(SideList.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.AllBoards, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("/boards$"));
        await Expect(Page.Locator("a.board-card")).ToHaveCountAsync(WorkbenchBoardCatalog.Boards.Count);
        await Expect(SideList).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task TheSidePanel_Should_FoldAwayAndBeRememberedAcrossSections()
    {
        await OpenBoards("/deploy");

        await Expect(SideList).ToBeVisibleAsync();

        await Press(Page.Locator("header.shell-header .side-toggle"));

        await Expect(SideList).ToBeHiddenAsync();
        await Press(Page.Locator("header.shell-header .section-menu button").First);
        await Press(Page.GetByRole(AriaRole.Menu).Locator($"[role='menuitemradio'][href='{WorkbenchUrls.Progress}']"));

        await Expect(Page).ToHaveURLAsync(new Regex("/progress$"));

        var tasks = Page.GetByRole(AriaRole.Navigation, new() { Name = WorkbenchStrings.ProgressTasks, Exact = true });

        await Expect(tasks).ToBeHiddenAsync();

        await Press(Page.Locator("header.shell-header .side-toggle"));

        await Expect(tasks).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheSidePanelsSearch_Should_FindABoardByWhatItSays()
    {
        await OpenBoards("/deploy");

        var search = SideList.GetByRole(AriaRole.Searchbox, new() { Name = WorkbenchStrings.SearchBoards });

        // Only the payments board names Mollie, and only in its content, not its title or summary.
        await search.FillAsync("Mollie");

        await Expect(SideList.Locator("a.item")).ToHaveCountAsync(1);
        await Expect(SideList.Locator("a.item")).ToHaveAttributeAsync("href", "/boards/payments");

        await search.FillAsync("no board says this");

        await Expect(SideList.Locator("a.item")).ToHaveCountAsync(0);
        await Expect(SideList.Locator(".no-match")).ToHaveTextAsync(WorkbenchStrings.NoSearchMatches);
    }

    [TestMethod]
    public async Task TheSidePanel_Should_FoldTheGuides_FindTheOtherSections_AndLeaveDeletingToTheAgent()
    {
        await OpenBoards("/payments");

        var rows = SideList.Locator(".item-row");

        await Expect(SideList.Locator(".show-all")).ToBeVisibleAsync(new() { Timeout = 10_000 });
        Assert.IsLessThan(WorkbenchBoardCatalog.Boards.Count, await rows.CountAsync(), "The guides are folded.");

        await Press(SideList.Locator(".show-all"));
        await Expect(rows).ToHaveCountAsync(WorkbenchBoardCatalog.Boards.Count);

        await Expect(SideList.Locator(".item-row:has(a[href='/boards/efcore']) .item-delete")).ToHaveCountAsync(0);
        await Press(SideList.Locator(".item-row:has(a[href='/boards/payments']) .item-delete"));

        var dialog = Page.GetByRole(AriaRole.Dialog);
        await Expect(dialog).ToContainTextAsync(WorkbenchStrings.DeleteByAiTitle);
        await Expect(dialog.Locator(".delete-prompt")).ToContainTextAsync(PaymentsTitle);
        await Press(dialog.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.GotIt }));
        await Expect(dialog).ToBeHiddenAsync();

        await SideList.GetByRole(AriaRole.Searchbox, new() { Name = WorkbenchStrings.SearchBoards }).FillAsync(WorkbenchStrings.ThemePageTitle);

        await Expect(SideList.Locator(".group-title").Filter(new() { HasText = string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.SearchAlsoIn, WorkbenchStrings.Pages) })).ToBeVisibleAsync();
        await Expect(SideList.Locator("a.item[href^='/pages/theme']")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AnUnknownBoard_Should_SaySoAndLeadBackToTheBoards()
    {
        await OpenBoards("/nothing-here");

        await Expect(Page.GetByText(WorkbenchStrings.BoardNotFound)).ToBeVisibleAsync();
        await Expect(Page.Locator(".missing a[href='/boards']")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheAddBuildingBoard_Should_JoinItsScreensWithLabeledArrowsAndShowThemOneByOne()
    {
        await OpenBoards("/add-building");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.SampleFlowBuildings, Level = 1, Exact = true })).ToBeVisibleAsync();
        await Flow.ScrollIntoViewIfNeededAsync();

        // The list, then the form and the map it leads to, each under its note, with an arrow to each named by what the user does.
        await Expect(Flow.Locator(".screen-note")).ToHaveTextAsync([WorkbenchStrings.SampleFlowBuildingsList, WorkbenchStrings.SampleFlowBuildingsForm, WorkbenchStrings.SampleFlowBuildingsMap]);
        await Expect(Flow).ToContainTextAsync(WorkbenchStrings.BuildingsAdd);
        await Expect(Flow).ToContainTextAsync(WorkbenchStrings.BuildingsMapView);

        // The form and the map are the page's own state, which reaches each screen's preview.
        await Expect(Screen("list").GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.BuildingsHeading })).ToBeVisibleAsync();
        await Expect(Screen("list").GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Screen("form").GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Screen("map").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsMapView, Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Screen("list").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsMapView, Exact = true })).Not.ToHaveAttributeAsync("aria-pressed", "true");

        // It opens on the first screen and steps to the next.
        await Expect(FlowButton(WorkbenchStrings.PreviousScreen)).ToBeDisabledAsync();
        await Expect(Flow.Locator(".screen-card.current iframe")).ToHaveAttributeAsync("data-screen-id", "list");

        await Press(FlowButton(WorkbenchStrings.NextScreen));

        await Expect(Flow.Locator(".screen-card.current iframe")).ToHaveAttributeAsync("data-screen-id", "form");

        await Press(FlowButton(WorkbenchStrings.NextScreen));

        await Expect(Flow.Locator(".screen-card.current iframe")).ToHaveAttributeAsync("data-screen-id", "map");
        await Expect(FlowButton(WorkbenchStrings.NextScreen)).ToBeDisabledAsync();

        await Press(Flow.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.FullScreen, Exact = true }));

        // The browser's full screen comes a round trip after the press, and until then the flow stays inside its block,
        // which the block's reveal leaves transformed; so it is waited for rather than measured at once.
        await Expect(Flow).ToHaveJSPropertyAsync("offsetWidth", Page.ViewportSize!.Width);
        await Expect(Flow).ToHaveJSPropertyAsync("offsetHeight", Page.ViewportSize!.Height);

        await Press(Flow.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ExitFullScreen, Exact = true }));

        await Expect(Flow.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.FullScreen, Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheDeployBoard_Should_DrawThisProjectsWayToItsUsers()
    {
        await OpenBoards("/deploy");

        var stops = Page.Locator(".pipeline .stop");

        await Expect(stops.First).ToContainTextAsync(WorkbenchStrings.DeployStopChanges);
        await Expect(stops.Last).ToContainTextAsync(WorkbenchStrings.DeployStopUsers);

        await Expect(Page.Locator(".box.app")).Not.ToHaveCountAsync(0);
        await Expect(Page.Locator(".setting").First).ToBeAttachedAsync();
    }

    [TestMethod]
    public async Task ThePaymentsBoard_Should_AnswerItsPicksAndKeepTheStoreTermsOneSize()
    {
        await OpenBoards("/payments");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = PaymentsTitle, Level = 1, Exact = true })).ToBeVisibleAsync();
        await Expect(Summary).Not.ToBeEmptyAsync();

        var summary = await Summary.InnerTextAsync();

        await Press(Page.Locator("#one-sale label", new() { HasText = "Subscription" }));

        await Expect(Summary).Not.ToHaveTextAsync(summary);

        summary = await Summary.InnerTextAsync();

        await Press(Page.Locator("#one-sale label", new() { HasText = "One-off" }));

        await Expect(Summary).Not.ToHaveTextAsync(summary);

        summary = await Summary.InnerTextAsync();

        await Page.Locator("#one-sale [role='slider'], #one-sale input[type='range']").First.FocusAsync();
        await Page.Keyboard.PressAsync("Home");

        await Expect(Summary).Not.ToHaveTextAsync(summary);

        var ways = Page.Locator("#stores .ways");
        var region = (string name) => Page.Locator("#stores .region-pick label", new() { HasTextRegex = new Regex($"^{name}$") });
        var height = () => ways.EvaluateAsync<double>("element => element.getBoundingClientRect().height");

        await Expect(ways).Not.ToBeEmptyAsync();

        var size = await height();

        foreach (var name in new[] { "US", "Elsewhere" })
        {
            var terms = await ways.InnerTextAsync();

            await Press(region(name));

            await Expect(ways).Not.ToHaveTextAsync(terms);
            Assert.AreEqual(size, await height(), 0.5, "The terms keep their size from one region to the next.");
        }
    }

    [TestMethod]
    public async Task ABlockOfAnyHeight_Should_ShowItsContentOnceItScrollsIntoView_WhileTheWorkbenchIsDisconnected()
    {
        await OpenBoards("/payments");

        var block = Page.Locator("article.board section.block").Last;
        var body = block.Locator(".block-body");

        await Expect(body).Not.ToBeInViewportAsync();

        // Taller than five screens, as a long list of cards on a phone makes a block.
        await body.EvaluateAsync("body => body.style.minHeight = `${window.innerHeight * 6}px`");

        // The page loses its connection to the server, as when the Workbench stops.
        await Page.EvaluateAsync("() => Blazor.pauseCircuit()");
        await block.EvaluateAsync("block => block.scrollIntoView({ block: 'start' })");

        await Expect(body).ToHaveCSSAsync("opacity", "1");
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task ABoard_Should_ReadInItsOwnLanguageInAPersianWorkbench()
    {
        await UseCulture("fa-IR");

        // Written in English, the payments board stays English and left to right.
        await OpenBoards("/payments");

        await Expect(Page.Locator("article.board")).ToHaveAttributeAsync("lang", "en");
        await Expect(Page.Locator("article.board")).ToHaveCSSAsync("direction", "ltr");

        // An English board's code keeps its monospace font there too.
        await OpenBoards("/efcore");

        await Expect(Page.Locator("article.board pre").First).ToHaveCSSAsync("font-family", new Regex("monospace$"));

        // The deploy board's words are the Workbench's own, so it reads in Persian, right to left.
        await OpenBoards("/deploy");

        await Expect(Page.Locator("article.board")).ToHaveAttributeAsync("lang", "fa-IR");
        await Expect(Page.Locator("article.board")).ToHaveCSSAsync("direction", "rtl");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = InCulture("fa-IR", nameof(WorkbenchStrings.DeployBoardTitle)), Level = 1 })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheHomePage_Should_LeadToTheBoards()
    {
        await Page.GotoAsync(Server.Address.ToString());

        var section = Page.Locator("#boards");

        await Expect(section.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.HomeBoardsTitle, Level = 2 })).ToBeVisibleAsync();

        foreach (var board in WorkbenchBoardCatalog.Boards.OrderByDescending(board => board.Newest).Take(3))
        {
            await Expect(section.Locator($"a.board-card[href='{WorkbenchUrls.Board(board.Id)}']")).ToBeVisibleAsync();
        }

        await Expect(section.Locator("a[href='/boards']")).ToBeVisibleAsync();
    }
}
