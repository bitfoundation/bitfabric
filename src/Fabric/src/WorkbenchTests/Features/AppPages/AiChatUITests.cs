using Bit.Fabric.Workbench.Components.Pages.AppPages.AiChat;
using Bit.Fabric.WorkbenchTests.Features.Chrome;

namespace Bit.Fabric.WorkbenchTests.Features.AppPages;

/// <summary>The app's AI chat on its page of the Workbench, which a link opens with an answer of each kind.</summary>
[TestClass, TestCategory("UITest")]
public class AiChatUITests : AppViewPageTest
{
    private Task Open(string answer) => OpenWorkbench(AiChatHost.PageKey, $"?{WorkbenchScenario.SwitchQueryPrefix}{AiChatHost.AnswerSwitch}={answer}");

    [TestMethod]
    public async Task NothingAsked_Should_ShowTheEmptyChat_AlsoAfterAnotherAnswer()
    {
        await Open("long");
        await Expect(View().Locator("table")).ToBeVisibleAsync();

        await Open(AiChatHost.NothingAsked);

        await Expect(View().Locator("textarea").Last).ToBeVisibleAsync();
        await Expect(View().Locator("table")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ALongAnswer_Should_BeFormatted()
    {
        await Open("long");

        await Expect(View().Locator("table").GetByRole(AriaRole.Row)).ToHaveCountAsync(3);
        await Expect(View().Locator("ol > li")).ToHaveCountAsync(3);
        await Expect(View().Locator("pre")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AnAnswerInSteps_Should_ShowWhatWasDone()
    {
        await Open("steps");

        await Expect(View().GetByText(AppStrings.AiChatToolThemeChange, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(View().GetByText(AppStrings.AiChatToolNavigation, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(View().GetByText(WorkbenchStrings.AiChatSampleAnswer)).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("signedin", "Greetings Yas!")]
    [DataRow("signedout", "Greetings!")]
    public async Task TheGreeting_Should_NameTheViewsUser(string auth, string greeting)
    {
        await OpenWorkbench(AiChatHost.PageKey, $"?auth={auth}");

        await Expect(View().GetByText(new Regex($"^{Regex.Escape(greeting)} "))).ToBeVisibleAsync();
    }

    /// <summary>It stays at its half, with its stop button, for as long as somebody looks at it.</summary>
    [TestMethod]
    public async Task AnAnswerStillArriving_Should_WaitUntilItIsStopped()
    {
        await Open("arriving");

        var stop = View().Locator(".chat").GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatStop, Exact = true });

        await Expect(View().Locator("ol > li")).ToHaveCountAsync(2);
        await Expect(stop).ToBeVisibleAsync();

        await Press(stop);

        await Expect(stop).ToHaveCountAsync(0);
    }

    [TestMethod]
    [DataRow("approval", nameof(AppStrings.AiChatApprovalApprove))]
    [DataRow("failure", nameof(AppStrings.AiChatRetry))]
    [DataRow("person", nameof(AppStrings.Send))]
    public async Task AnAnswerThatAsksForSomething_Should_OfferIt(string answer, string buttonKey)
    {
        await Open(answer);

        await Expect(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.ResourceManager.GetString(buttonKey), Exact = true }).First).ToBeVisibleAsync();
    }
}
