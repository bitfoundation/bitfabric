using Boilerplate.Workbench.Components.Boards;
using Boilerplate.Workbench.Components.Pages.Boards.DocsStart;
using Boilerplate.Workbench.Components.Pages.Boards.EfCore;

namespace Boilerplate.WorkbenchTests.Features.Boards;

/// <summary>
/// A guide board is a tour, through the Entity Framework Core one: Next and Back step through its stops and the rail goes
/// straight to any of them, a check says why a pick is wrong and which one is right, to a screen reader too, another pick
/// replaces it, a reload comes back to the same stop and answers, and the last stop leads on to the next guide.
/// </summary>
[TestClass, TestCategory("UITest")]
public class GuideBoardsUITests : WorkbenchPageTest
{
    private static GuideStop[] Stops => EfCoreTourFacts.Stops;

    /// <summary>The guides in reading order, as their group on /boards lists them.</summary>
    private static List<WorkbenchBoard> Guides => WorkbenchBoardCatalog.Groups.First(group => group.Kind is WorkbenchBoardKind.Guide).Boards;

    private static GuideOption RightAnswer => EfCoreTourFacts.Version.Check.Options.First(option => option.IsRight);

    private static GuideOption WrongAnswer => EfCoreTourFacts.Version.Check.Options.First(option => option.IsRight is false);

    private ILocator Rail => Page.GetByRole(AriaRole.List, new() { Name = "Stops", Exact = true });

    private ILocator RailStop(GuideStop stop) => Rail.GetByRole(AriaRole.Button, new() { Name = stop.Title, Exact = true });

    private ILocator StopTitle => Page.Locator(".stop .stop-title");

    private ILocator StopCount => Page.Locator(".stop .stop-count");

    private ILocator FootButton(string name) => Page.Locator(".stop-foot").GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator Check => Page.Locator(".stop .check");

    private ILocator Option(GuideOption option) => Check.GetByRole(AriaRole.Button, new() { Name = option.Text, Exact = true });

    private ILocator Answered => Page.Locator(".number", new() { HasText = "checks answered" }).Locator(".number-value");

    // Waits for the page to answer clicks, which a prerendered page doesn't yet.
    private async Task OpenGuide()
    {
        await Page.GotoAsync(new Uri(Server.Address, "boards/efcore").ToString());
        await WaitUntilInteractive();
    }

    [TestMethod, EverySurface]
    public async Task AGuideBoard_Should_StepThroughItsStopsAndGoToAnyFromTheRail(WorkbenchSurface surface)
    {
        await OpenGuide();

        await Expect(Rail.GetByRole(AriaRole.Button)).ToHaveCountAsync(Stops.Length);
        await Expect(StopTitle).ToHaveTextAsync(Stops[0].Title);
        await Expect(StopCount).ToHaveTextAsync($"Stop 1 of {Stops.Length}");
        await Expect(RailStop(Stops[0])).ToHaveClassAsync(new Regex(@"\bcurrent\b"));
        await Expect(FootButton("Back")).ToBeDisabledAsync();

        await Press(FootButton($"Next: {Stops[1].Title}"));

        await Expect(StopTitle).ToHaveTextAsync(Stops[1].Title);
        await Expect(StopCount).ToHaveTextAsync($"Stop 2 of {Stops.Length}");
        await Expect(RailStop(Stops[1])).ToHaveClassAsync(new Regex(@"\bcurrent\b"));
        await Expect(RailStop(Stops[0])).Not.ToHaveClassAsync(new Regex(@"\bcurrent\b"));

        await Press(FootButton("Back"));

        await Expect(StopTitle).ToHaveTextAsync(Stops[0].Title);

        // Next from the stop before the last reaches the last, whose next is the guide read after this one.
        await Press(RailStop(Stops[^2]));
        await Press(FootButton($"Next: {Stops[^1].Title}"));

        await Expect(StopTitle).ToHaveTextAsync(Stops[^1].Title);
        await Expect(StopCount).ToHaveTextAsync($"Stop {Stops.Length} of {Stops.Length}");
        await Expect(Page.Locator(".stop-foot").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Next") })).ToHaveCountAsync(0);

        var next = Guides[Guides.FindIndex(guide => guide.Id == "efcore") + 1];
        await Press(Page.Locator(".stop-foot").GetByRole(AriaRole.Link, new() { Name = $"Next guide: {next.TitleKey}", Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex($"/boards/{next.Id}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = next.TitleKey, Level = 1, Exact = true })).ToBeInViewportAsync();
    }

    [TestMethod, OnDesktops]
    public async Task TheLastGuide_Should_LeadBackToAllTheDocs(WorkbenchSurface surface)
    {
        await Page.GotoAsync(new Uri(Server.Address, $"boards/{Guides[^1].Id}").ToString());
        await WaitUntilInteractive();

        await Press(Rail.GetByRole(AriaRole.Button).Last);
        await Press(Page.Locator(".stop-foot").GetByRole(AriaRole.Link, new() { Name = "Back to all the docs", Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex($"/boards/{DocsStartBoard.Id}$"));
    }

    [TestMethod, EverySurface]
    public async Task AGuideBoardsCheck_Should_SayWhyAPickIsWrongAndWhichIsRight(WorkbenchSurface surface)
    {
        await OpenGuide();

        await Press(RailStop(EfCoreTourFacts.Version));

        await Expect(Check.GetByRole(AriaRole.Heading)).ToHaveTextAsync(EfCoreTourFacts.Version.Check.Question);
        await Expect(Check.Locator(".option-why")).ToHaveCountAsync(0);
        await Expect(Check.GetByRole(AriaRole.Status)).ToBeEmptyAsync();

        // A wrong pick says why, and shows the right one with its own reason; the marks and colors are said in words too.
        await Press(Option(WrongAnswer));

        await Expect(Option(WrongAnswer)).ToHaveClassAsync(new Regex(@"\bwrong\b"));
        await Expect(Option(WrongAnswer).Locator(".option-why")).ToHaveTextAsync(WrongAnswer.Why);
        await Expect(Option(RightAnswer)).ToHaveClassAsync(new Regex(@"\bright\b"));
        await Expect(Option(RightAnswer).Locator(".option-why")).ToHaveTextAsync(RightAnswer.Why);
        await Expect(Check.GetByRole(AriaRole.Status)).ToHaveTextAsync($"Not right. {WrongAnswer.Why} The right answer: {RightAnswer.Text}. {RightAnswer.Why}");
        await Expect(RailStop(EfCoreTourFacts.Version)).ToHaveClassAsync(new Regex(@"\bdone\b"));
        await Expect(Answered).ToHaveTextAsync($"1/{Stops.Length}");

        // Another pick replaces it.
        await Press(Option(RightAnswer));

        await Expect(Option(WrongAnswer)).Not.ToHaveClassAsync(new Regex(@"\bwrong\b"));
        await Expect(Option(WrongAnswer).Locator(".option-why")).ToHaveCountAsync(0);
        await Expect(Option(RightAnswer).Locator(".option-why")).ToHaveTextAsync(RightAnswer.Why);
        await Expect(Check.GetByRole(AriaRole.Status)).ToHaveTextAsync($"Right. {RightAnswer.Why}");
        await Expect(Answered).ToHaveTextAsync($"1/{Stops.Length}");
    }

    [TestMethod, EverySurface]
    public async Task AGuideBoard_Should_ComeBackAsLeftAfterAReload(WorkbenchSurface surface)
    {
        await OpenGuide();

        await Press(RailStop(EfCoreTourFacts.Version));
        await Press(Option(RightAnswer));

        await WaitUntilSaved($"efcore/{EfCoreTourFacts.Version.Check.Id}={RightAnswer.Id}");
        await Page.ReloadAsync();
        await WaitUntilInteractive();

        await Expect(StopTitle).ToHaveTextAsync(EfCoreTourFacts.Version.Title);
        await Expect(Option(RightAnswer)).ToHaveClassAsync(new Regex(@"\bright\b"));
        await Expect(RailStop(EfCoreTourFacts.Version)).ToHaveClassAsync(new Regex(@"\bdone\b"));
        await Expect(Answered).ToHaveTextAsync($"1/{Stops.Length}");
    }
}
