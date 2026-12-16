//+:cnd:noEmit
//#if (signalR == true)
namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>The app's AI chat panel over a view, which answers from the Workbench's sample hub as it would from the app's server.</summary>
[TestClass, TestCategory("UITest")]
public class AiChatPanelUITests : AppViewPageTest
{
    [TestMethod, EverySurface]
    public async Task TheChatPanel_Should_AnswerAQuestionWithTheSampleAnswer(WorkbenchSurface surface)
    {
        await OpenWorkbench("settings");

        await Press(View().Locator(".open-panel-button"));

        var prompt = View().Locator("textarea").Last;
        await prompt.FillAsync("Hello");
        await prompt.PressAsync("Enter");

        await Expect(View().GetByText(WorkbenchStrings.AiChatSampleAnswer)).ToBeVisibleAsync();
        await Expect(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatPanelPrompt2, Exact = true })).ToBeVisibleAsync();
    }
}
//#endif
