namespace Bit.Fabric.WorkbenchTests.Features.Boards;

/// <summary>
/// The boards an agent builds instead of a long answer in the chat, through the deployments board: the section's own board
/// lists them, each opens on its own address with every board in the side panel, whose search reads what they say, a block of
/// any height shows its content once it scrolls into view, even while the Workbench is disconnected, a board reads in its own
/// language whatever the Workbench's, and the home page leads to them.
/// </summary>
[TestClass, TestCategory("UITest")]
public class BoardsUITests : WorkbenchPageTest
{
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

    [TestMethod]
    public async Task TheBoards_Should_ListEveryBoardAndOpenOne()
    {
        await OpenBoards();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.Boards, Level = 1, Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("a.board-card")).ToHaveCountAsync(WorkbenchBoardCatalog.Boards.Count);

        await Press(Kind(WorkbenchStrings.BoardKindReport).Locator("a.board-card[href='/boards/deployments']"));

        await Expect(Page).ToHaveURLAsync(new Regex("/boards/deployments$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.DeploymentsBoardTitle, Level = 1, Exact = true })).ToBeVisibleAsync();
        await Expect(SideList.Locator("[aria-current='page']")).ToHaveAttributeAsync("href", "/boards/deployments");
    }

    // A phone keeps the list of boards folded behind the header's button.
    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task APhone_Should_OpenTheListOfBoardsOverTheBoardFromTheHeader(WorkbenchSurface surface)
    {
        await OpenBoards("/deployments");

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
        await OpenBoards("/deployments");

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
        await OpenBoards("/deployments");

        var search = SideList.GetByRole(AriaRole.Searchbox, new() { Name = WorkbenchStrings.SearchBoards });

        // The board says this only in its content, not in its title or summary.
        await search.FillAsync("Pick what to look for");

        await Expect(SideList.Locator("a.item")).ToHaveCountAsync(1);
        await Expect(SideList.Locator("a.item")).ToHaveAttributeAsync("href", "/boards/deployments");

        await search.FillAsync("no board says this");

        await Expect(SideList.Locator("a.item")).ToHaveCountAsync(0);
        await Expect(SideList.Locator(".no-match")).ToHaveTextAsync(WorkbenchStrings.NoSearchMatches);
    }

    [TestMethod]
    public async Task TheSidePanel_Should_LeaveDeletingToTheAgentAndFindTheOtherSections()
    {
        await OpenBoards("/deployments");

        await Press(SideList.Locator(".item-row:has(a[href='/boards/deployments']) .item-delete"));

        var dialog = Page.GetByRole(AriaRole.Dialog);
        await Expect(dialog).ToContainTextAsync(WorkbenchStrings.DeleteByAiTitle);
        await Expect(dialog.Locator(".delete-prompt")).ToContainTextAsync(WorkbenchStrings.DeploymentsBoardTitle);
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
    public async Task ABlockOfAnyHeight_Should_ShowItsContentOnceItScrollsIntoView_WhileTheWorkbenchIsDisconnected()
    {
        await OpenBoards("/deployments");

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

        await OpenBoards("/deployments");

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Page.Locator("article.board")).ToHaveAttributeAsync("lang", "en");
        await Expect(Page.Locator("article.board")).ToHaveCSSAsync("direction", "ltr");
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
