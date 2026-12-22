namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// Leaving comments: picking a spot on a view, on a desktop with Comment mode and on a phone with the Tools panel's button, the
/// composer, replies, resolving, reopening, deleting, the Open and Done lists, the pins and Show the view.
/// </summary>
[TestClass, TestCategory("UITest")]
public class ReviewUITests : ReviewPageTest
{
    private static readonly WorkbenchReviewAnchor headingSpot = new("h2", null, WorkbenchStrings.ShiftsHeading, 0.5, 0.5);

    // A dialog this button opens, in the page's own state, which tells a press that reached the page from one that didn't.
    private const string OpenEditorState = """{"buildings":{"Draft":{"id":"d98de887-43b0-49c3-8b78-fd6161c7337d","name":"","city":"","province":"Groningen","type":"Museum","year":2026,"height":null,"floors":null,"latitude":52.2,"longitude":5.3},"IsDraftNew":true}}""";

    private ILocator ShiftsHeading => View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ShiftsHeading });

    private ILocator AddBuilding => View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsAdd, Exact = true });

    private ILocator BuildingEditor => View().GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true });

    /// <summary>Opens the shifts page without comments, as a press where a pin is opens that pin's thread.</summary>
    private async Task OpenShiftsWithNoPins(string query = "")
    {
        await ClearComments("shifts");
        await OpenWorkbench("shifts", query);
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task AComment_Should_BePinnedOnTheSpotItWasLeftOnAndReachTheAgent(WorkbenchSurface surface)
    {
        await OpenShiftsWithNoPins("?theme=dark");

        await PickSpot(ShiftsHeading);

        await Expect(Tools.Locator(".composer")).ToContainTextAsync(WorkbenchStrings.ShiftsHeading);

        var text = Unique("Make the heading bolder");

        await Composer.FillAsync(text);
        await Press(ToolsButton(WorkbenchStrings.Send));

        await Expect(ThreadWith(text)).ToBeVisibleAsync();
        await Expect(Composer).ToHaveCountAsync(0);

        var threads = await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Any(t => t.Messages.FirstOrDefault()?.Text == text));
        var thread = threads.Single(t => t.Messages[0].Text == text);

        Assert.AreEqual("shifts", thread.PageKey);
        Assert.AreEqual("?theme=dark", thread.Query);
        Assert.AreEqual(WorkbenchStrings.ShiftsHeading, thread.Anchor.Text);
        Assert.IsTrue(thread.HasState, "The view's page state was saved with the comment.");

        await CloseTools();

        await Expect(Pin(thread.Id)).ToBeVisibleAsync();
        await Expect(Pin(thread.Id)).ToHaveTextAsync(thread.Number.ToString(CultureInfo.InvariantCulture));
        await ExpectPinOn(Pin(thread.Id), ShiftsHeading);
    }

    [TestMethod]
    public async Task PickingALink_Should_NotLeaveThePage()
    {
        await OpenShiftsWithNoPins();

        var url = Page.Url;

        await PickSpot(View().Locator("a[href]:visible").Last);

        await Expect(ShiftsHeading).ToBeVisibleAsync();

        Assert.AreEqual(url, Page.Url);
    }

    [TestMethod]
    public async Task CommentMode_Should_OpenTheToolsWhenTheyAreFoldedAway()
    {
        await OpenShiftsWithNoPins();

        await Button(WorkbenchStrings.Tools).ClickAsync();
        await Expect(Button(WorkbenchStrings.Tools)).ToHaveAttributeAsync("aria-expanded", "false");

        await PickSpot(ShiftsHeading);

        await Expect(Button(WorkbenchStrings.Tools)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Composer).ToBeInViewportAsync();
    }

    [TestMethod]
    public async Task UseThePage_Should_LeaveCommentModeAndGiveThePageBack()
    {
        await OpenWorkbench("buildings");
        await StartPicking();

        // While picking, a page's button neither acts on a key nor on a click: the click picks it.
        await AddBuilding.FocusAsync();
        await AddBuilding.PressAsync("Enter");
        await AddBuilding.PressAsync("Space");
        await Press(AddBuilding);

        await Expect(Composer).ToBeVisibleAsync();

        await Press(ToolsButton(WorkbenchStrings.Cancel));

        await Expect(BuildingEditor).ToHaveCountAsync(0);

        await Button(WorkbenchStrings.ModeBrowse).ClickAsync();

        await Expect(Button(WorkbenchStrings.ModeComment)).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("data-wb-mode", WorkbenchModes.Comment);
        await Expect(BuildingEditor).ToHaveCountAsync(0);

        await AddBuilding.ClickAsync();

        await Expect(BuildingEditor).ToBeVisibleAsync();
        await Expect(Composer).ToHaveCountAsync(0);
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task TheBannersCancel_Should_LeavePickingAndGiveThePageBack(WorkbenchSurface surface)
    {
        await OpenWorkbench("buildings");
        await StartPicking();

        await Press(PickBanner.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Cancel, Exact = true }));

        await Expect(PickBanner).ToHaveCountAsync(0);
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("data-wb-mode", WorkbenchModes.Comment);

        await Press(AddBuilding);

        await Expect(BuildingEditor).ToBeVisibleAsync();
        await Expect(Composer).ToHaveCountAsync(0);
        await Expect(Tools).ToHaveAttributeAsync("inert", string.Empty);
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task ATapOnThePage_Should_OpenTheToolsWithTheDraftAndEndPicking(WorkbenchSurface surface)
    {
        await OpenWorkbench("buildings");
        await StartPicking();

        // A look at the tools doesn't end picking.
        await OpenTools();
        await Expect(ToolsButton(WorkbenchStrings.PinComment)).ToBeVisibleAsync();
        await CloseTools();

        await Expect(PickBanner).ToBeVisibleAsync();

        await Press(AddBuilding);

        await ExpectToolsOpen();
        await Expect(Composer).ToBeVisibleAsync();
        await Expect(Composer).ToBeFocusedAsync();
        await Expect(PickBanner).ToHaveCountAsync(0);
        await Expect(Tools.GetByText(WorkbenchStrings.DataStateHint)).ToHaveCountAsync(0);

        var text = Unique("Half a thought");

        await Composer.FillAsync(text);
        await CloseTools();

        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("data-wb-mode", WorkbenchModes.Comment);
        await Expect(DraftPin).ToBeVisibleAsync();
        await Expect(BuildingEditor).ToHaveCountAsync(0);

        await Press(DraftPin);

        await ExpectToolsOpen();
        await Expect(Composer).ToHaveValueAsync(text);

        await CloseTools();
        await Press(AddBuilding);

        await Expect(BuildingEditor).ToBeVisibleAsync();
        await Expect(Tools).ToHaveAttributeAsync("inert", string.Empty);

        await OpenTools();

        await Expect(Composer).ToHaveValueAsync(text);
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task ASwipeWhilePicking_Should_ScrollThePageAndPickNothing(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme");
        await StartPicking();

        var heading = View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First;
        var before = await heading.BoundingBoxAsync();

        Assert.IsNotNull(before);

        await SwipeUp(fromY: 600, toY: 300);

        await WorkbenchTestReviewer.WaitFor(async () => (await heading.BoundingBoxAsync())!.Y, y => y < before.Y - 50);

        await Expect(PickBanner).ToBeVisibleAsync();
        await Expect(Composer).ToHaveCountAsync(0);
        await Expect(Tools).ToHaveAttributeAsync("inert", string.Empty);
    }

    [TestMethod]
    public async Task TheComposersCancel_Should_DropTheDraftAndItsPin()
    {
        await OpenShiftsWithNoPins();

        await PickSpot(ShiftsHeading);

        var text = Unique("Not worth saying");

        await Composer.FillAsync(text);
        await Press(ToolsButton(WorkbenchStrings.Cancel));

        await Expect(Composer).ToHaveCountAsync(0);
        await Expect(DraftPin).ToHaveCountAsync(0);
        await Expect(ThreadWith(text)).ToHaveCountAsync(0);

        Assert.DoesNotContain(t => t.Messages[0].Text == text, await Server.Agent.GetThreads(CancellationToken.None));

        await PickSpot(ShiftsHeading);

        await Expect(Composer).ToHaveValueAsync(string.Empty);
    }

    [TestMethod]
    public async Task YourName_Should_SignTheCommentAndThePagesStatusAndStayAfterAReload()
    {
        var name = $"Nora {Guid.NewGuid().ToString("N")[..6]}";
        var text = Unique("Signed");

        await ClearPageStatus("shifts");
        await OpenShiftsWithNoPins();

        await PickSpot(ShiftsHeading);

        var nameField = Tools.GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.YourName, Exact = true });

        await nameField.FillAsync(name);
        await Composer.FillAsync(text);
        await Press(ToolsButton(WorkbenchStrings.Send));

        await Expect(ThreadWith(text).Locator(".message:not(.auto-reply) .message-author")).ToContainTextAsync(name);

        await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Any(t => t.Messages[0].Text == text && t.Messages[0].Author == name));

        await Press(ToolsButton(WorkbenchStrings.PageStatusApproved));

        await Expect(SetByLine).ToContainTextAsync(name);

        var pages = await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetPages(CancellationToken.None), all => all.GetValueOrDefault("shifts")?.Status is WorkbenchPageStatus.Approved);

        Assert.AreEqual(name, pages["shifts"].By);

        await Page.ReloadAsync();
        await WaitForViews();
        await OpenReview();

        await Expect(ToolsButton(WorkbenchStrings.PageStatusApproved)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(SetByLine).ToContainTextAsync(name);

        await PickSpot(View().Locator(".filters"));

        await Expect(nameField).ToHaveValueAsync(name);
    }

    [TestMethod]
    public async Task ResolvingAComment_Should_MoveItUnderDoneAndReopeningBackUnderOpen()
    {
        await ClearComments("settings");

        var text = Unique("Done soon");
        var other = Unique("Something else");
        var answer = Unique("An answer");
        var id = await SeedComment("settings", text);
        var otherId = await SeedComment("settings", other);

        await OpenWorkbench("settings");
        await OpenReview();

        await Expect(ListButton(WorkbenchStrings.OpenComments)).ToHaveTextAsync(ListName(WorkbenchStrings.OpenComments, 2));
        await Expect(ListButton(WorkbenchStrings.DoneComments)).ToHaveTextAsync(ListName(WorkbenchStrings.DoneComments, 0));

        await OpenThread(text);
        await Press(ThreadWith(text).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Resolve, Exact = true }));

        await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Single(t => t.Id == id).Status is WorkbenchReviewStatus.Done);

        await Expect(ListButton(WorkbenchStrings.DoneComments)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(ListButton(WorkbenchStrings.DoneComments)).ToHaveTextAsync(ListName(WorkbenchStrings.DoneComments, 1));
        await Expect(ListButton(WorkbenchStrings.OpenComments)).ToHaveTextAsync(ListName(WorkbenchStrings.OpenComments, 1));
        await Expect(ThreadWith(text).Locator(".thread-status")).ToHaveTextAsync(WorkbenchStrings.ReviewStatusDone);

        await Press(ListButton(WorkbenchStrings.OpenComments));

        await Expect(ThreadWith(other)).ToBeVisibleAsync();
        await Expect(ThreadWith(text)).ToHaveCountAsync(0);

        // Any change to the review draws the page again, which keeps the list picked though the selected thread is done.
        await Server.Agent.Reply("Claude Code", otherId, answer, CancellationToken.None);

        await Expect(Tools.Locator(".from-agent").Filter(new() { HasText = answer })).ToBeVisibleAsync();
        await Expect(ListButton(WorkbenchStrings.OpenComments)).ToHaveAttributeAsync("aria-pressed", "true");

        await Press(ListButton(WorkbenchStrings.DoneComments));
        await OpenThread(text);
        await Press(ThreadWith(text).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Reopen, Exact = true }));

        await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Single(t => t.Id == id).Status is WorkbenchReviewStatus.Open);

        await Expect(ListButton(WorkbenchStrings.OpenComments)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(ListButton(WorkbenchStrings.OpenComments)).ToHaveTextAsync(ListName(WorkbenchStrings.OpenComments, 2));
        await Expect(ThreadWith(text).Locator(".thread-status")).ToHaveTextAsync(WorkbenchStrings.ReviewStatusOpen);
    }

    [TestMethod]
    public async Task DeletingAComment_Should_AskOnceMoreAndRemoveItEverywhere()
    {
        var text = Unique("Never mind");
        var other = Unique("Another comment");
        var id = await SeedComment("shifts", text, anchor: headingSpot);

        await SeedComment("shifts", other);

        await OpenWorkbench("shifts");
        await OpenReview();
        await OpenThread(text);

        await Expect(Pin(id)).ToBeVisibleAsync();

        var delete = ThreadWith(text).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.DeleteComment });

        await Press(delete);
        await Expect(delete).ToContainTextAsync(WorkbenchStrings.DeleteCommentConfirm);

        // Opening another thread takes the question back.
        await OpenThread(other);
        await OpenThread(text);

        await Expect(delete).Not.ToContainTextAsync(WorkbenchStrings.DeleteCommentConfirm);

        await Press(delete);
        await Expect(delete).ToContainTextAsync(WorkbenchStrings.DeleteCommentConfirm);
        await Expect(ThreadWith(text)).ToBeVisibleAsync();

        await Press(delete);

        await Expect(ThreadWith(text)).ToHaveCountAsync(0);
        await Expect(Pin(id)).ToHaveCountAsync(0);
        await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Any(t => t.Id == id) is false);
    }

    [TestMethod]
    public async Task TheReviewTab_Should_CountTheOpenCommentsLive()
    {
        await ClearComments("settings");

        await OpenWorkbench("settings");

        var count = Page.Locator("#wb-tab-review .tab-count");

        await Expect(count).ToHaveCountAsync(0);

        var id = await SeedComment("settings", Unique("Counted"));

        await Expect(count).ToHaveTextAsync("1");

        await SeedComment("settings", Unique("Counted too"));

        await Expect(count).ToHaveTextAsync("2");

        await Server.Agent.SetStatus("Claude Code", id, WorkbenchReviewStatus.Done, CancellationToken.None);

        await Expect(count).ToHaveTextAsync("1");
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task ShowTheView_Should_PutTheViewInTheCommentsScenarioAndState(WorkbenchSurface surface)
    {
        var text = Unique("About the editor in dark");

        await SeedComment("buildings", text, "?theme=dark", OpenEditorState);

        await OpenWorkbench("buildings");

        await Expect(BuildingEditor).ToHaveCountAsync(0);
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));

        await OpenReview();

        await Expect(ThreadWith(text).Locator(".thread-element")).ToContainTextAsync(SomeSpot.Component!);
        await Expect(ThreadWith(text).Locator(".thread-view")).ToContainTextAsync(WorkbenchStrings.ThemeDark);

        await OpenThread(text);
        await Press(ThreadWith(text).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ShowView }));

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?theme=dark$"));
        await WaitForViews();

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(BuildingEditor).ToBeVisibleAsync();

        if (IsPhone)
        {
            await Expect(Tools).ToHaveAttributeAsync("inert", string.Empty);
        }
    }

    [TestMethod]
    public async Task ShowTheView_Should_BringBackThePageAsItWasWhenTheCommentWasLeft()
    {
        var text = Unique("About the editor");

        await ClearComments("buildings");
        await OpenWorkbench("buildings");

        await Press(AddBuilding);
        await Expect(BuildingEditor).ToBeVisibleAsync();

        await LeaveAComment(BuildingEditor, text);

        await Button(WorkbenchStrings.ModeBrowse).ClickAsync();

        await Press(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Cancel, Exact = true }));
        await Expect(BuildingEditor).ToHaveCountAsync(0);

        await Press(ThreadWith(text).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ShowView }));

        await WaitForViews();
        await Expect(BuildingEditor).ToBeVisibleAsync();
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task APinWhilePicking_Should_OpenItsThread(WorkbenchSurface surface)
    {
        var text = Unique("Pinned");
        var other = Unique("Pinned as well");
        var id = await SeedComment("shifts", text, anchor: headingSpot);

        await SeedComment("shifts", other, anchor: headingSpot with { X = 0.2 });

        await OpenWorkbench("shifts");
        await StartPicking();

        await Expect(Pin(id)).ToBeVisibleAsync();
        await Expect(Composer).ToHaveCountAsync(0);

        await Press(Pin(id));

        await ExpectToolsOpen();
        await Expect(ThreadWith(text).Locator("button.thread-head")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Composer).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ASelectedPin_Should_OpenItsThreadOutsideCommentModeToo()
    {
        var text = Unique("Selected");
        var id = await SeedComment("shifts", text, anchor: headingSpot);

        await OpenWorkbench("shifts");

        await Expect(Pin(id)).ToHaveCountAsync(0);

        await OpenReview();
        await OpenThread(text);
        await Press(ThreadWith(text).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ShowView }));
        await WaitForViews();

        await Expect(Pin(id)).ToBeVisibleAsync();

        await OpenTab(WorkbenchModes.ViewColumn);
        await Press(Pin(id));

        await Expect(Page.Locator("#wb-tab-review")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(ThreadWith(text).Locator("button.thread-head")).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [TestMethod]
    public async Task WhatsTyped_Should_StayWhileTheReviewIsOutOfSight()
    {
        var commentText = Unique("A comment half typed");
        var replyText = Unique("A reply half typed");
        var thread = Unique("To be answered");

        await ClearComments("shifts");
        await SeedComment("shifts", thread);

        await OpenWorkbench("shifts");

        await PickSpot(ShiftsHeading);
        await Composer.FillAsync(commentText);

        await LeaveTheToolsAndComeBack();

        await Expect(Composer).ToHaveValueAsync(commentText);
        await Expect(ToolsButton(WorkbenchStrings.Send)).ToBeEnabledAsync();

        await Press(ToolsButton(WorkbenchStrings.Send));
        await Expect(ThreadWith(commentText)).ToBeVisibleAsync();

        await OpenThread(thread);
        await ReplyBox.FillAsync(replyText);

        await LeaveTheToolsAndComeBack();

        await Expect(ReplyBox).ToHaveValueAsync(replyText);

        await OpenThread(commentText);

        await Expect(ReplyBox).ToHaveValueAsync(string.Empty);
    }

    [TestMethod]
    public async Task AnotherPage_Should_ListItsOwnCommentsAndNotInheritTheDraft()
    {
        var text = Unique("About the shifts");
        var onTheme = Unique("On the theme page");

        await SeedComment("theme", onTheme);

        await OpenShiftsWithNoPins();

        await PickSpot(ShiftsHeading);
        await Composer.FillAsync(text);

        await Expect(ThreadWith(onTheme)).ToHaveCountAsync(0);

        await Press(Page.GetByRole(AriaRole.Navigation, new() { Name = WorkbenchStrings.Pages }).GetByRole(AriaRole.Link).Filter(new() { HasText = WorkbenchStrings.ThemePageTitle }));

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/theme"));
        await WaitForViews();
        await OpenReview();

        await Expect(ThreadWith(onTheme)).ToBeVisibleAsync();
        await Expect(Composer).ToHaveCountAsync(0);
        await Expect(DraftPin).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ADoneCommentsPin_Should_LeaveAndShowOnlyWhileItsThreadIsOpen()
    {
        var text = Unique("Finished and looked at again");
        var id = await SeedComment("shifts", text, anchor: headingSpot);

        await OpenWorkbench("shifts");
        await StartPicking();

        await Expect(Pin(id)).ToBeVisibleAsync();

        await Server.Agent.SetStatus("Claude Code", id, WorkbenchReviewStatus.Done, CancellationToken.None);

        await Expect(Pin(id)).ToHaveCountAsync(0);

        await Button(WorkbenchStrings.ModeBrowse).ClickAsync();
        await OpenReview();
        await Press(ListButton(WorkbenchStrings.DoneComments));
        await OpenThread(text);

        await Expect(Pin(id)).ToBeVisibleAsync();

        await Press(ThreadWith(text).Locator("button.thread-head"));

        await Expect(Pin(id)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task APin_Should_StayOnItsElementAsThePageScrolls()
    {
        var text = Unique("Follow the heading");
        var heading = View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First;
        var id = await SeedComment("theme", text, anchor: new("h2", null, WorkbenchStrings.ThemeHeading, 0.1, 0.5));

        await OpenWorkbench("theme");
        await StartPicking();

        await Expect(Pin(id)).ToBeVisibleAsync();

        var (_, before) = await PinTip(Pin(id));

        await heading.EvaluateAsync("e => { let scroller = e.parentElement; while (scroller && !(scroller.scrollHeight > scroller.clientHeight && /auto|scroll/.test(getComputedStyle(scroller).overflowY))) scroller = scroller.parentElement; (scroller ?? e.ownerDocument.scrollingElement).scrollTop += 40; }");

        await WorkbenchTestReviewer.WaitFor(() => PinTip(Pin(id)), tip => Math.Abs(tip.Y - before) > 10);

        await WorkbenchTestReviewer.WaitFor(() => IsPinOn(Pin(id), heading), isOn => isOn);
    }

    [TestMethod]
    public async Task ACommentInOneOfSeveralViews_Should_BeLeftOnThatView()
    {
        await OpenWorkbench("shifts");

        await Button(WorkbenchStrings.Compare).ClickAsync();
        await Page.GetByText(WorkbenchStrings.CompareThemes, new() { Exact = true }).ClickAsync();

        await Expect(Page.Locator(".pane")).ToHaveCountAsync(2);
        await WaitForViews();

        var panes = await Page.Locator("iframe[data-pane-id]").EvaluateAllAsync<string[]>("frames => frames.map(f => f.dataset.paneId)");
        var text = Unique("Only in the dark");

        await StartPickingInEveryView();
        await View(panes[1]).GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ShiftsHeading }).ClickAsync();
        await Composer.FillAsync(text);

        await Expect(View(panes[1]).Locator(".wb-pin[data-id='draft']")).ToBeVisibleAsync();
        await Expect(View(panes[0]).Locator(".wb-pin[data-id='draft']")).ToHaveCountAsync(0);

        await Composer.PressAsync("Control+Enter");

        var threads = await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Any(t => t.Messages[0].Text == text));

        Assert.AreEqual(WorkbenchThemeMode.Dark, threads.Single(t => t.Messages[0].Text == text).Scenario.Theme);
    }

    [TestMethod, OnDesktops]
    public async Task TheReviewTab_Should_StartACommentOnTheInspectedComponent(WorkbenchSurface surface)
    {
        await OpenWorkbench("shifts");

        await Button(WorkbenchStrings.ModeInspect).ClickAsync();
        await ShiftsHeading.ClickAsync();

        await Expect(Page.Locator(".component-panel .parameter").First).ToBeVisibleAsync();

        await OpenReview();

        await Expect(Composer).ToBeVisibleAsync();
        await Expect(Tools.Locator(".composer")).ToContainTextAsync(WorkbenchStrings.ShiftsHeading);

        await Press(ToolsButton(WorkbenchStrings.Cancel));

        await Expect(Composer).ToHaveCountAsync(0);

        // Going back to the tab doesn't start it again.
        await OpenTab(WorkbenchModes.ViewColumn);
        await OpenReview();

        await Expect(Composer).ToHaveCountAsync(0);
    }

    private async Task StartPickingInEveryView()
    {
        await Button(WorkbenchStrings.ModeComment).ClickAsync();
        await Expect(Button(WorkbenchStrings.ModeComment)).ToHaveAttributeAsync("aria-pressed", "true");
    }

    private static async Task<(float X, float Y)> PinTip(ILocator pin)
    {
        var box = await pin.BoundingBoxAsync();

        Assert.IsNotNull(box);

        return (box.X, box.Y + box.Height);
    }

    /// <summary>The pin's tip, its bottom left corner, sits on the element it was left on.</summary>
    private static async Task ExpectPinOn(ILocator pin, ILocator element)
    {
        Assert.IsTrue(await IsPinOn(pin, element), "The pin isn't on the element it was left on.");
    }

    private static async Task<bool> IsPinOn(ILocator pin, ILocator element)
    {
        var box = await element.BoundingBoxAsync();

        Assert.IsNotNull(box);

        var (tipX, tipY) = await PinTip(pin);

        return tipX >= box.X - 1 && tipX <= box.X + box.Width + 1 && tipY >= box.Y - 1 && tipY <= box.Y + box.Height + 1;
    }
}
