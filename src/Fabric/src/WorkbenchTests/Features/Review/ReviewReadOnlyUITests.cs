namespace Bit.Fabric.WorkbenchTests.Features.Review;

/// <summary>The review without an agent: a copy like a published demo, where comments still work and little else changes.</summary>
[TestClass, TestCategory("UITest")]
public class ReviewReadOnlyUITests : ReviewPageTest
{
    private const string AgentName = "Claude Code";

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task CommentMode_Should_OpenTheReviewAndStartAComment(WorkbenchSurface surface)
    {
        // An agent the review remembers as just seen is still offline here.
        await Server.Agent.Wait(AgentName, long.MaxValue, TimeSpan.Zero, CancellationToken.None);

        await OpenWorkbench("assistant");

        await Button(WorkbenchStrings.ModeText).ClickAsync();
        await Expect(Page.Locator(".text-panel")).ToBeVisibleAsync();

        await Button(WorkbenchStrings.ModeComment).ClickAsync();

        await Expect(Page.Locator(".text-panel")).ToHaveCountAsync(0);
        await Expect(AgentLine).ToHaveTextAsync(WorkbenchStrings.AgentOffline);
        await Expect(Button(WorkbenchStrings.ModeComment)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(View().Locator("html")).ToHaveAttributeAsync("data-wb-mode", WorkbenchModes.Comment);

        await View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantConversations, Exact = true }).ClickAsync();

        await Expect(Composer).ToBeVisibleAsync();
        await Expect(View().Locator(".history-sheet")).ToBeHiddenAsync();
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task ThePhonesTools_Should_OfferThePinWithThePageStillInUse(WorkbenchSurface surface)
    {
        await OpenWorkbench("assistant");
        await OpenTools();

        await Expect(ToolsButton(WorkbenchStrings.PinComment)).ToBeVisibleAsync();
        await Expect(AgentLine).ToHaveTextAsync(WorkbenchStrings.AgentOffline);

        await CloseTools();

        await Expect(PickBanner).ToHaveCountAsync(0);

        await Press(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantConversations, Exact = true }));

        await Expect(View().Locator(".history-sheet")).ToBeVisibleAsync();
        await Expect(Tools).ToHaveAttributeAsync("inert", string.Empty);
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task TheNoticeOnEveryPage_Should_SayNoAgentIsConnected(WorkbenchSurface surface)
    {
        foreach (var url in new[] { WorkbenchUrls.Home, WorkbenchUrls.Page("theme"), WorkbenchUrls.Boards, WorkbenchUrls.Board("deployments"), WorkbenchUrls.Progress, "/pages/no-such-page" })
        {
            await Page.GotoAsync(new Uri(Server.Address, url).ToString());

            await Expect(Page.GetByRole(AriaRole.Status).Filter(new() { HasText = WorkbenchStrings.AgentNotConnected })).ToBeVisibleAsync();
        }
    }
}
