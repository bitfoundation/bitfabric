//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>The tour of what the home page promises, which shows each feature for real in the views and then puts them back.</summary>
[TestClass, TestCategory("UITest")]
public class TourUITests : WorkbenchPageTest
{
    private ILocator Next => Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourNext, Exact = true });

    private ILocator Popover => Page.Locator(".bit-bonboarding-popover");

    private ILocator Views => Page.Locator("iframe[data-pane-id]");

    private ILocator Mode(string name) => Page.Locator(".modes").GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static readonly Regex onTheBoards = new("/boards");

    /// <summary>The steps up to and including the Boards one, after the first.</summary>
    private static readonly string[] stepsToBoards = [WorkbenchStrings.HomeWhyHeadStartTitle, WorkbenchStrings.HomeWhyDevicesTitle, WorkbenchStrings.HomeWhyStatesTitle, WorkbenchStrings.HomeWhyStoresTitle, WorkbenchStrings.HomeWhyRealTitle, WorkbenchStrings.HomeWhyLiveTitle, WorkbenchStrings.HomeWhyProgressTitle, WorkbenchStrings.HomeBigBoardsTitle];

    /// <summary>The Boards step, on the Boards section; in the template, on the example board, its flow's three live screens in sight.</summary>
    private async Task ExpectTheBoardsFlow()
    {
        await Expect(Page).ToHaveURLAsync(onTheBoards);
        //#if (IsInsideProjectTemplate == true)
        await Expect(Page).ToHaveURLAsync(new Regex("/boards/add-building$"));
        await Expect(Page.Locator(".board-flow")).ToBeVisibleAsync();
        await Expect(Page.Locator(".board-flow .screen-card")).ToHaveCountAsync(3);
        //#endif
    }

    private async Task Advance(string nextTitle)
    {
        await Press(Next);
        await Expect(Popover.GetByText(nextTitle, new() { Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheTour_Should_ShowEachFeatureAndPutTheViewsBack()
    {
        await Page.GotoAsync(Server.Address.ToString());
        await WaitUntilInteractive();
        await Press(Page.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.HomeStartHere, Exact = true }));

        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyAgentsTitle, new() { Exact = true })).ToBeVisibleAsync();

        await Advance(WorkbenchStrings.HomeWhyHeadStartTitle);

        await Advance(WorkbenchStrings.HomeWhyDevicesTitle);
        await Expect(Views).ToHaveCountAsync(2);

        await Advance(WorkbenchStrings.HomeWhyStatesTitle);
        await Expect(Views).ToHaveCountAsync(1);
        await Expect(Page).ToHaveURLAsync(new Regex("data=loading"));
        await Expect(Page.Locator("[data-bonboarding-anchor='data-states']")).ToBeInViewportAsync();

        await Advance(WorkbenchStrings.HomeWhyStoresTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("backdrop=ocean"));

        await Advance(WorkbenchStrings.HomeWhyRealTitle);
        await Expect(Mode(WorkbenchStrings.ModeInspect)).ToHaveAttributeAsync("aria-pressed", "true");
        //#if (IsInsideProjectTemplate == true)
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/shifts"));
        await Expect(View().Locator(".shifts")).ToBeVisibleAsync();
        //#endif

        await Advance(WorkbenchStrings.HomeWhyLiveTitle);
        await Expect(Page.Locator("#wb-tab-review")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));

        await Advance(WorkbenchStrings.HomeWhyProgressTitle);
        await Expect(Page).ToHaveURLAsync(new Regex($"{WorkbenchUrls.Progress}$"));
        await Expect(Page.Locator("[data-bonboarding-anchor='progress-list']")).ToBeVisibleAsync();

        await Advance(WorkbenchStrings.HomeBigBoardsTitle);
        await ExpectTheBoardsFlow();

        await Advance(WorkbenchStrings.HomeWhyManyAppsTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/landing-minimal"));
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.NotchHeroTitle, Level = 1, Exact = true })).ToBeVisibleAsync();

        await Advance(WorkbenchStrings.HomeWhySafeTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));

        await Advance(WorkbenchStrings.HomeWhyCustomizeTitle);

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourDone, Exact = true }));

        await Expect(Popover).ToHaveCountAsync(0);
        await Expect(Views).ToHaveCountAsync(1);
        await Expect(Page.Locator("#wb-tab-view")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Mode(WorkbenchStrings.ModeBrowse)).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [TestMethod]
    public async Task LeavingTheTourOnAnotherPage_Should_GoBackToThePageAndTheTabItStartedFrom()
    {
        await OpenWorkbench("theme", "?device=desktop-1536");

        await Press(Page.Locator("#wb-tab-checks"));
        await Expect(Page.Locator("#wb-tab-checks")).ToHaveAttributeAsync("aria-selected", "true");

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourStart, Exact = true }));

        foreach (var title in (string[])[.. stepsToBoards, WorkbenchStrings.HomeWhyManyAppsTitle])
        {
            await Advance(title);
        }

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/landing-minimal"));

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourSkip, Exact = true }));

        await Expect(Popover).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/theme.*device=desktop-1536"));
        await Expect(Mode(WorkbenchStrings.ModeBrowse)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page.Locator("#wb-tab-view")).ToHaveAttributeAsync("aria-selected", "true");
    }

    [TestMethod]
    public async Task TheBackButtonAndLeavingTheTourOnABoard_Should_KeepTheStepsAndBringBackTheViewsItStartedFrom()
    {
        await OpenWorkbench("theme", "?device=desktop-1536&theme=dark");

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourStart, Exact = true }));

        foreach (var title in (string[])[.. stepsToBoards, WorkbenchStrings.HomeWhyManyAppsTitle])
        {
            await Advance(title);
        }

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/landing-minimal"));
        await Expect(View().Locator(".lp-minimal")).ToBeVisibleAsync();

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourBack, Exact = true }));
        await Expect(Popover.GetByText(WorkbenchStrings.HomeBigBoardsTitle, new() { Exact = true })).ToBeVisibleAsync();
        await ExpectTheBoardsFlow();

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourBack, Exact = true }));
        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyProgressTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{WorkbenchUrls.Progress}$"));

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourBack, Exact = true }));
        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyLiveTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("#wb-tab-review")).ToHaveAttributeAsync("aria-selected", "true");

        await Advance(WorkbenchStrings.HomeWhyProgressTitle);
        await Advance(WorkbenchStrings.HomeBigBoardsTitle);
        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourSkip, Exact = true }));

        await Expect(Popover).ToHaveCountAsync(0);
        await Expect(Views).ToHaveCountAsync(1);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/theme.*theme=dark.*device=desktop-1536"));
    }

    private async Task ExpectAboveTheCard(ILocator target)
    {
        await Expect(target).ToBeVisibleAsync();

        // Measured where it comes to rest, as the page list slides in when its step shows it.
        await WaitUntilAtRest(target);

        var box = await target.BoundingBoxAsync();
        var card = await Popover.BoundingBoxAsync();

        Assert.IsLessThanOrEqualTo(card!.Y, box!.Y + box.Height);
        Assert.IsGreaterThanOrEqualTo(0, box.X);
        Assert.IsLessThanOrEqualTo(Page.ViewportSize!.Width, box.X + box.Width);
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task TheTourOnAPhone_Should_ShowEachFeatureAboveItsCardAndGiveThePhoneLayoutBack(WorkbenchSurface surface)
    {
        await Page.GotoAsync(Server.Address.ToString());
        await WaitUntilInteractive();
        await Press(Page.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.HomeStartHere, Exact = true }));

        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyAgentsTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator(".phone-layout")).ToHaveCountAsync(0);

        await Advance(WorkbenchStrings.HomeWhyHeadStartTitle);
        await ExpectAboveTheCard(Page.Locator(".navigator-column"));

        await Advance(WorkbenchStrings.HomeWhyDevicesTitle);
        await Expect(Views).ToHaveCountAsync(2);
        await ExpectAboveTheCard(Views.First);
        await ExpectAboveTheCard(Views.Last);

        await Advance(WorkbenchStrings.HomeWhyStatesTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("data=loading"));
        await ExpectAboveTheCard(Views.First);
        await ExpectAboveTheCard(Page.Locator("[data-bonboarding-anchor='data-states']"));
        await Press(Page.Locator("[data-bonboarding-anchor='data-states']").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.DataError }));
        await Expect(Page).ToHaveURLAsync(new Regex("data=error"));

        await Advance(WorkbenchStrings.HomeWhyStoresTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("backdrop=ocean"));
        await ExpectAboveTheCard(Views.First);
        await ExpectAboveTheCard(Page.Locator("[data-bonboarding-anchor='screenshot']"));

        await Advance(WorkbenchStrings.HomeWhyRealTitle);
        await Expect(Mode(WorkbenchStrings.ModeInspect)).ToHaveAttributeAsync("aria-pressed", "true");
        await ExpectAboveTheCard(Page.Locator(".modes"));
        await ExpectAboveTheCard(Page.Locator("#wb-inspector"));
        //#if (IsInsideProjectTemplate == true)
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/shifts"));
        //#endif

        await Advance(WorkbenchStrings.HomeWhyLiveTitle);
        await ExpectAboveTheCard(Page.Locator("#wb-inspector"));
        await Expect(Page.Locator("#wb-tab-review")).ToHaveAttributeAsync("aria-selected", "true");

        await Advance(WorkbenchStrings.HomeWhyProgressTitle);
        await Expect(Page).ToHaveURLAsync(new Regex($"{WorkbenchUrls.Progress}$"));
        await ExpectAboveTheCard(Page.Locator(".progress-content h1"));

        await Advance(WorkbenchStrings.HomeBigBoardsTitle);
        await ExpectTheBoardsFlow();
        //#if (IsInsideProjectTemplate == true)
        await ExpectAboveTheCard(Page.Locator(".board-flow .flow-bar"));
        //#endif

        await Advance(WorkbenchStrings.HomeWhyManyAppsTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/landing-minimal"));
        await ExpectAboveTheCard(Views.First);

        await Advance(WorkbenchStrings.HomeWhySafeTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));

        await Advance(WorkbenchStrings.HomeWhyCustomizeTitle);

        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourDone, Exact = true }));

        await Expect(Popover).ToHaveCountAsync(0);
        await Expect(Page.Locator(".phone-view iframe")).ToBeVisibleAsync();
        await Expect(Page.Locator(".workbench")).ToHaveCountAsync(0);
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task TheBackButtonOnAPhonesBoardsStep_Should_GoBackAStepAndKeepTheViewsDrawn(WorkbenchSurface surface)
    {
        await Page.GotoAsync(new Uri(Server.Address, "pages/assistant?tour=true").ToString());
        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyAgentsTitle, new() { Exact = true })).ToBeVisibleAsync();

        foreach (var title in stepsToBoards)
        {
            await Advance(title);
        }

        await Expect(Page).ToHaveURLAsync(onTheBoards);

        await Page.GoBackAsync();

        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyProgressTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{WorkbenchUrls.Progress}$"));

        // The card's own Back reloads the view during the step that hides it: it has to keep a size there, or its page draws nothing.
        await Advance(WorkbenchStrings.HomeBigBoardsTitle);
        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourBack, Exact = true }));
        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyProgressTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Press(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.TourBack, Exact = true }));
        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyLiveTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Views).ToHaveCountAsync(1);
        Assert.IsNotNull(await Views.First.BoundingBoxAsync());
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task TheTourOnASidewaysPhone_Should_ShowTheCardBesideTheViews(WorkbenchSurface surface)
    {
        await Page.SetViewportSizeAsync(844, 390);
        await Page.GotoAsync(new Uri(Server.Address, "pages/assistant?tour=true").ToString());
        await Expect(Popover.GetByText(WorkbenchStrings.HomeWhyAgentsTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Advance(WorkbenchStrings.HomeWhyHeadStartTitle);
        await Advance(WorkbenchStrings.HomeWhyDevicesTitle);
        await Expect(Views).ToHaveCountAsync(2);

        var view = await Views.Last.BoundingBoxAsync();
        var card = await Popover.BoundingBoxAsync();

        Assert.IsLessThanOrEqualTo(card!.X, view!.X + view.Width);
    }
}
