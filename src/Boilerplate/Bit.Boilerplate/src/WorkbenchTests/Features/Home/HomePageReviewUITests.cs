using Boilerplate.WorkbenchTests.Features.Review;

namespace Boilerplate.WorkbenchTests.Features.Home;

/// <summary>What the home page's cards say about the review: a page's status and its open comments, which a copy without an agent shows too.</summary>
[TestClass, TestCategory("UITest")]
public class HomePageReviewUITests : ReviewPageTest
{
    private const string PageKey = "assistant";

    private ILocator Card => Page.Locator("a.page-card").Filter(new() { HasText = WorkbenchStrings.AssistantTitle });

    private static string OpenComments(int count) => string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.OpenCommentsCount, count);

    private async Task OpenHome()
    {
        await Page.GotoAsync(Server.Address.ToString());
        await WaitUntilInteractive();
    }

    [TestMethod, OnDesktops]
    public async Task ThePagesCard_Should_ShowItsStatusAndCountOnlyItsOpenComments(WorkbenchSurface surface)
    {
        await ClearComments(PageKey);
        await ClearPageStatus(PageKey);

        await OpenHome();

        await Expect(Card.Locator(".page-title")).ToBeVisibleAsync();
        await Expect(Card.Locator(".page-review")).ToHaveCountAsync(0);

        await SeedComment(PageKey, Unique("Open"));

        await Expect(Card.Locator(".review-count")).ToHaveTextAsync(OpenComments(1));

        await SeedComment(PageKey, Unique("Open too"));

        var done = await SeedComment(PageKey, Unique("Done"));

        await Server.ReviewHost.EditAsync(WorkbenchReviewDocument.Id, document => WorkbenchReviewDocument.SetStatus(document.GetMap("threads"), done, WorkbenchReviewStatus.Done, fromAgent: true));
        await Server.ReviewHost.EditAsync(WorkbenchReviewDocument.Id, document => WorkbenchReviewDocument.SetPageStatus(document.GetMap("pages"), PageKey, WorkbenchPageStatus.Approved, "Sara"));

        await OpenHome();

        await Expect(Card.Locator(".review-count")).ToHaveTextAsync(OpenComments(2));
        await Expect(Card.Locator(".review-status")).ToHaveTextAsync(WorkbenchStrings.PageStatusApproved);

        await ClearComments(PageKey);
        await ClearPageStatus(PageKey);
    }
}
