//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>The app's AI chat panel over a view, which answers from the Workbench's sample hub as it would from the app's server.</summary>
[TestClass, TestCategory("UITest")]
public class AiChatPanelUITests : AppViewPageTest
{
    [TestMethod]
    public async Task TheChatPanel_Should_AnswerAQuestionWithTheSampleAnswer()
    {
        await OpenWorkbench("settings");

        await Press(View().Locator(".open-panel-button"));

        var prompt = View().Locator("textarea").Last;
        await prompt.FillAsync("Hello");
        await prompt.PressAsync("Enter");

        await Expect(View().GetByText(WorkbenchStrings.AiChatSampleAnswer)).ToBeVisibleAsync();
        await Expect(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AiChatAskPerson, Exact = true })).ToBeVisibleAsync();
    }

    //#if (multitenant == true)
    [TestMethod]
    public async Task TurnedOffInTheAppSettings_TheChatButton_Should_BeGone()
    {
        await OpenWorkbench("app-settings");

        await Expect(View().Locator(".open-panel-button")).ToBeVisibleAsync();

        await Press(View().GetByRole(AriaRole.Combobox, new() { Name = AppStrings.AppSettingAiChat, Exact = true }));
        await Press(View().GetByRole(AriaRole.Option, new() { Name = AppStrings.FeatureAccessOff, Exact = true }));
        await Press(View().Locator(".setting", new() { HasText = AppStrings.AppSettingAiChatDescription }).GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }));

        await Expect(View().Locator(".open-panel-button")).ToHaveCountAsync(0);
    }
    //#endif

    /// <summary>During a voice call the button widens towards the page, so on the side it was dragged to it would leave the screen.</summary>
    [TestMethod]
    public async Task DraggedToTheOtherSide_TheButtonOfAVoiceCall_Should_WidenTowardsThePageAndStayThereAsTheCallEnds()
    {
        await OpenPreview("ai-chat-button");

        var inCall = Page.Locator(".open-panel-button.in-call");
        var button = Page.Locator(".open-panel-button").Nth(2);
        var display = button.Locator(".display");

        await Expect(inCall).ToHaveCountAsync(1);

        var (atTheEnd, widenedAtTheEnd) = ((await button.BoundingBoxAsync())!, (await display.BoundingBoxAsync())!);

        Assert.IsLessThan(atTheEnd.X - 8, widenedAtTheEnd.X, "It widens away from the edge it starts at.");

        var atTheStart = await DragToTheStart(button);

        await WorkbenchTestReviewer.WaitFor(async () => (await display.BoundingBoxAsync())!, widened => widened.X >= atTheStart.X - 1 && widened.X + widened.Width > atTheStart.X + atTheStart.Width + 8);

        // The button takes a click right after a drag for the drag's end
        await Page.WaitForTimeoutAsync(500);

        await button.ClickAsync();
        await Expect(inCall).ToHaveCountAsync(0);
        Assert.AreEqual(atTheStart.X, (await button.BoundingBoxAsync())!.X, 1, "It moved as the call ended.");

        await button.ClickAsync();
        await Expect(inCall).ToHaveCountAsync(1);
        Assert.AreEqual(atTheStart.X, (await button.BoundingBoxAsync())!.X, 1, "It moved as the call started.");

        Assert.AreEqual("none", await button.EvaluateAsync<string>("button => getComputedStyle(button).touchAction"), "A finger can't drag it any more.");
    }

    private async Task<LocatorBoundingBoxResult> DragToTheStart(ILocator button)
    {
        var box = (await button.BoundingBoxAsync())!;

        await Page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(0, box.Y + box.Height / 2, new() { Steps = 10 });
        await Page.Mouse.UpAsync();

        return (await button.BoundingBoxAsync())!;
    }
}
