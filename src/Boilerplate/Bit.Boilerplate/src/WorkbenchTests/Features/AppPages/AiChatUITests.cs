using Boilerplate.Workbench.Components.Pages.AppPages.AiChat;
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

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
    public async Task AnAnswerInSteps_Should_ShowWhatWasDone()
    {
        await Open("steps");

        await Expect(View().GetByText(AppStrings.AiChatToolThemeChange, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(View().GetByText(AppStrings.AiChatToolNavigation, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(View().GetByText(WorkbenchStrings.AiChatSampleAnswer)).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("signedin", " Yas")]
    [DataRow("signedout", "")]
    public async Task TheGreeting_Should_NameTheViewsUser(string auth, string name)
    {
        await OpenWorkbench(AiChatHost.PageKey, $"?auth={auth}");

        // Up to the assistant's own name
        var greeting = AppStrings.AiChatPanelInitialResponse.Split("{1}")[0].Replace("{0}", name).TrimEnd();
        await Expect(View().GetByText(new Regex($"^{Regex.Escape(greeting)}"))).ToBeVisibleAsync();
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

    [TestMethod]
    public async Task AnApproval_Should_SayItsReasonOnce()
    {
        await Open("approval");

        await Expect(View().GetByText(AppStrings.AiChatApprovalClearAppFilesSignOut, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(View().GetByText(AppStrings.AiChatApprovalClearAppFilesDescription)).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task ANextQuestionInAnotherLanguage_Should_KeepItsQuestionMarkAtTheEnd()
    {
        await OpenWorkbench(AiChatHost.PageKey, $"?culture=fa-IR&{WorkbenchScenario.SwitchQueryPrefix}{AiChatHost.AnswerSwitch}=steps");
        await Expect(View().Locator("html")).ToHaveAttributeAsync("dir", "rtl");

        var question = View().Locator(".bit-aicms-fup button").First;
        await Expect(question).ToBeVisibleAsync();

        Assert.IsTrue(await question.EvaluateAsync<bool>("""
            button => {
                const walker = document.createTreeWalker(button, NodeFilter.SHOW_TEXT, node => node.data.trim() ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_SKIP);
                const text = walker.nextNode();
                text.data = 'How long does it take?';
                const at = index => { const range = document.createRange(); range.setStart(text, index); range.setEnd(text, index + 1); return range.getBoundingClientRect().left; };
                return at(text.data.length - 1) > at(0);
            }
            """), "The question mark of an English question stands before it.");
    }
}
