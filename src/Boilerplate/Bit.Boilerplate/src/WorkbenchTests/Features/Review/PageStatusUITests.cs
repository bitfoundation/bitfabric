namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>A page's review status: draft, in review, approved or built, set in the review or by the agent, shown in the review and a desktop's top bar.</summary>
[TestClass, TestCategory("UITest")]
public class PageStatusUITests : ReviewPageTest
{
    private const string AgentName = "Claude Code";

    private ILocator TopBarStatus => Page.Locator(".topbar .page-status");

    private static string TextOf(WorkbenchPageStatus status) => status switch
    {
        WorkbenchPageStatus.InReview => WorkbenchStrings.PageStatusInReview,
        WorkbenchPageStatus.Approved => WorkbenchStrings.PageStatusApproved,
        WorkbenchPageStatus.Built => WorkbenchStrings.PageStatusBuilt,
        _ => WorkbenchStrings.PageStatusDraft
    };

    [TestMethod]
    public async Task TheStatusButtons_Should_SetTheStatusEverywhere()
    {
        await ClearPageStatus("settings");

        await OpenWorkbench("settings");
        await OpenReview();

        foreach (var status in Enum.GetValues<WorkbenchPageStatus>().Reverse())
        {
            await Press(ToolsButton(TextOf(status)));

            await Expect(ToolsButton(TextOf(status))).ToHaveAttributeAsync("aria-pressed", "true");
            await Expect(TopBarStatus).ToHaveTextAsync(TextOf(status));

            await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetPages(CancellationToken.None), pages => pages.GetValueOrDefault("settings")?.Status == status);
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task WithoutAnAgent_Should_ShowTheStatusAsPlainText(WorkbenchSurface surface)
    {
        await Server.Agent.SetPageStatus(AgentName, "settings", WorkbenchPageStatus.InReview, CancellationToken.None);

        await OpenWorkbench("settings");
        await OpenReview();

        await Expect(Tools.GetByText(WorkbenchStrings.PageStatusInReview, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(SetByLine).ToContainTextAsync(AgentName);

        foreach (var status in Enum.GetValues<WorkbenchPageStatus>())
        {
            await Expect(ToolsButton(TextOf(status))).ToHaveCountAsync(0);
        }

        await Expect(TopBarStatus).ToHaveTextAsync(WorkbenchStrings.PageStatusInReview);
    }
}
