namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>The AI assistant in a view: the suggested questions and a typed one, each answer with its card, tools and approval, the history, a new chat, the model, a failed answer, and all of it after a reload.</summary>
[TestClass, TestCategory("UITest")]
public class AssistantUITests : ShowcaseUITest
{
    private const string PageKey = "assistant";

    private ILocator Conversation => View().GetByRole(AriaRole.Log);

    private ILocator Messages => Conversation.GetByRole(AriaRole.Article);

    private ILocator Reply => Messages.Last;

    private ILocator Prompt => View().GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.AssistantPromptPlaceholder });

    private ILocator Send => ViewButton(WorkbenchStrings.AssistantSend);

    private ILocator Title => View().Locator(".chat-title");

    private ILocator ModelPicker => View().GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.AssistantModel });

    private ILocator History => View().GetByRole(AriaRole.Navigation, new() { Name = WorkbenchStrings.AssistantConversations, Exact = true }).Locator("visible=true");

    private ILocator HistoryRow(string title) => History.GetByRole(AriaRole.Button, new() { Name = title, Exact = true });

    private ILocator Allow => ViewButton(WorkbenchStrings.AssistantApprove);

    private ILocator TheWelcome => View().GetByText(WorkbenchStrings.AssistantWelcomeTitle);

    /// <summary>The figure of the sales card, which a sample chat and the sales question answer with.</summary>
    private ILocator SalesFigure => Reply.Locator(".card .card-value");

    private ILocator Reasoning => Reply.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(Regex.Escape(WorkbenchStrings.AssistantReasonedFor).Replace(@"\{0}", ".+")) });

    private ILocator Tool(string name) => Reply.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(Regex.Escape(name)) });

    private async Task Ask(string suggestion)
    {
        await Press(ViewButton(suggestion));
    }

    /// <summary>Waits until the reply has finished, which is when its Regenerate button shows.</summary>
    private async Task ExpectTheReplyToFinish()
    {
        await Expect(Reply.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantRegenerate, Exact = true })).ToBeVisibleAsync();
    }

    private async Task OpenHistory()
    {
        await Press(ViewButton(WorkbenchStrings.AssistantConversations));
        await Expect(History).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheSalesQuestion_Should_ReasonCallItsToolAndAnswerWithACard()
    {
        await OpenWorkbench(PageKey);

        await Ask(WorkbenchStrings.AssistantSalesPrompt);

        await Expect(Messages.First).ToContainTextAsync(WorkbenchStrings.AssistantSalesPrompt);
        await Expect(Title).ToHaveTextAsync(WorkbenchStrings.AssistantSalesPrompt);

        await ExpectTheReplyToFinish();

        await Expect(Reasoning).ToBeVisibleAsync();
        await Expect(SalesFigure).ToHaveTextAsync(new Regex(@"\d"));
        await Expect(Reply.Locator(".card .card-change")).ToHaveTextAsync(new Regex(@"\d"));
        await Expect(Reply.GetByRole(AriaRole.List, new() { Name = WorkbenchStrings.AssistantSources })).ToBeVisibleAsync();
        await Expect(TheWelcome).ToHaveCountAsync(0);

        var tool = Tool(WorkbenchStrings.AssistantToolSales);

        await Expect(tool).ToHaveAttributeAsync("aria-expanded", "false");

        await Press(tool);

        await Expect(tool).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantResult);
    }

    [TestMethod]
    public async Task TheStockOrder_Should_WaitForApprovalEachTimeUntilItIsAlwaysAllowed()
    {
        const string order = "PO-1042";

        await OpenWorkbench(PageKey);

        await Ask(WorkbenchStrings.AssistantStockPrompt);

        await Expect(Reply.Locator(".card")).ToBeVisibleAsync();
        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantOrderReason);

        await Press(Allow);

        await ExpectTheReplyToFinish();
        await Expect(Reply).ToContainTextAsync(order);
        await Expect(Allow).ToHaveCountAsync(0);

        async Task AskAgain(int messages)
        {
            await Prompt.FillAsync(WorkbenchStrings.AssistantStockPrompt);
            await Press(Send);
            await Expect(Messages).ToHaveCountAsync(messages);
        }

        await AskAgain(4);
        await Press(ViewButton(WorkbenchStrings.AssistantReject));

        await ExpectTheReplyToFinish();
        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantOrderSkipped);
        await Expect(Reply).Not.ToContainTextAsync(order);

        await AskAgain(6);
        await Press(ViewButton(WorkbenchStrings.AssistantApproveAlways));

        await ExpectTheReplyToFinish();
        await Expect(Reply).ToContainTextAsync(order);

        await AskAgain(8);

        await ExpectTheReplyToFinish();
        await Expect(Reply).ToContainTextAsync(order);
        await Expect(Allow).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ThePromoQuestion_Should_WriteADocumentThatRegenerateWritesAgain()
    {
        await OpenWorkbench(PageKey);

        await Ask(WorkbenchStrings.AssistantPromoPrompt);

        await ExpectTheReplyToFinish();

        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantPromoAnswer);
        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantPromoTitle);
        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantPromoDraft);

        await Press(Reply.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantRegenerate, Exact = true }));

        await Expect(ViewButton(WorkbenchStrings.AssistantStop)).ToBeVisibleAsync();
        await ExpectTheReplyToFinish();

        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantPromoAnswer);
    }

    [TestMethod]
    public async Task ATypedQuestion_Should_GetTheAnswerForAnythingElse()
    {
        await OpenWorkbench(PageKey);

        await Expect(Send).ToBeDisabledAsync();

        await Prompt.FillAsync("What is the meaning of life?");

        await Expect(Send).ToBeEnabledAsync();

        await Press(Send);

        await Expect(Messages.First).ToContainTextAsync("What is the meaning of life?");
        await ExpectTheReplyToFinish();

        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantFallbackAnswer);
        await Expect(Prompt).ToHaveValueAsync(string.Empty);
    }

    [TestMethod]
    public async Task TheEnterKey_Should_SendAndShiftEnterShouldNot()
    {
        await OpenWorkbench(PageKey);

        await Prompt.FillAsync("First line");
        await Prompt.PressAsync("Shift+Enter");

        await Expect(Messages).ToHaveCountAsync(0);

        await Prompt.PressAsync("Enter");

        await Expect(Messages).Not.ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Stop_Should_EndTheReplyAndSaySo()
    {
        await OpenWorkbench(PageKey, "?data=slow");

        await Ask(WorkbenchStrings.AssistantSalesPrompt);

        await Press(ViewButton(WorkbenchStrings.AssistantStop));

        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantStopped);
        await Expect(ViewButton(WorkbenchStrings.AssistantStop)).ToHaveCountAsync(0);

        await Expect(Prompt).ToBeEditableAsync();
    }

    [TestMethod]
    public async Task EditingAQuestion_Should_AnswerTheNewOne()
    {
        await OpenWorkbench(PageKey);

        await Prompt.FillAsync("A first thought");
        await Press(Send);
        await ExpectTheReplyToFinish();

        await Press(Messages.First.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantEdit, Exact = true }));

        var editor = Messages.First.GetByRole(AriaRole.Textbox);

        await editor.FillAsync(WorkbenchStrings.AssistantStaffPrompt);
        await Press(Messages.First.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantSave, Exact = true }));

        await Expect(Messages.First).ToContainTextAsync(WorkbenchStrings.AssistantStaffPrompt);
        await ExpectTheReplyToFinish();

        await Expect(Tool(WorkbenchStrings.AssistantToolTeam)).ToBeVisibleAsync();
        await Expect(Reply).ToContainTextAsync("Saleh");
    }

    [TestMethod]
    public async Task Copy_Should_SayItCopied()
    {
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);

        await OpenWorkbench(PageKey);

        await Prompt.FillAsync("Anything");
        await Press(Send);
        await ExpectTheReplyToFinish();

        await Press(Reply.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantCopy, Exact = true }));

        await Expect(Reply.GetByRole(AriaRole.Status).Filter(new() { HasText = WorkbenchStrings.AssistantCopied })).ToHaveCountAsync(1);

        Assert.Contains(WorkbenchStrings.AssistantFallbackAnswer, await View().Locator("html").EvaluateAsync<string>("() => navigator.clipboard.readText()"));
    }

    [TestMethod]
    public async Task AnAttachedFile_Should_GoAwayWhenRemovedOrGoWithTheMessage()
    {
        await OpenWorkbench(PageKey);

        var file = new FilePayload { Name = "stock.txt", MimeType = "text/plain", Buffer = "Oat milk"u8.ToArray() };
        var composer = View().Locator(".chat");

        await View().Locator("input[type='file']").SetInputFilesAsync(file);

        await Expect(composer).ToContainTextAsync("stock.txt");
        await Expect(Send).ToBeEnabledAsync();

        await Press(composer.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(Regex.Escape(WorkbenchStrings.AssistantRemove)) }));

        await Expect(composer).Not.ToContainTextAsync("stock.txt");

        await View().Locator("input[type='file']").SetInputFilesAsync(file);
        await Expect(composer).ToContainTextAsync("stock.txt");

        await Prompt.FillAsync("Anything");
        await Press(Send);
        await ExpectTheReplyToFinish();

        await Expect(Messages.First).ToContainTextAsync("Anything");
        await Expect(Messages.First).ToContainTextAsync("stock.txt");
        await Expect(composer.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(Regex.Escape(WorkbenchStrings.AssistantRemove)) })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AConversationItsFeedbackAndAHalfWrittenPrompt_Should_StayAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await Ask(WorkbenchStrings.AssistantSalesPrompt);
        await ExpectTheReplyToFinish();

        var helpful = Reply.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantHelpful, Exact = true });
        var notHelpful = Reply.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantNotHelpful, Exact = true });

        await Expect(helpful).ToHaveAttributeAsync("aria-pressed", "false");

        await Press(helpful);

        await Expect(helpful).ToHaveAttributeAsync("aria-pressed", "true");

        await Prompt.FillAsync("Half a thought");
        await Expect(Send).ToBeEnabledAsync();

        await ReloadTheView();

        await Expect(Messages).ToHaveCountAsync(2);
        await Expect(Title).ToHaveTextAsync(WorkbenchStrings.AssistantSalesPrompt);
        await Expect(SalesFigure).ToHaveTextAsync(new Regex(@"\d"));
        await Expect(helpful).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Prompt).ToHaveValueAsync("Half a thought");

        await Press(notHelpful);

        await Expect(notHelpful).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(helpful).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [TestMethod]
    public async Task TheModel_Should_DecideOnReasoningAndStayAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await Pick(ModelPicker, WorkbenchStrings.AssistantModelQuick);

        await Expect(ModelPicker).ToContainTextAsync(WorkbenchStrings.AssistantModelQuick);

        await Ask(WorkbenchStrings.AssistantStaffPrompt);
        await ExpectTheReplyToFinish();

        await Expect(Reasoning).ToHaveCountAsync(0);

        await ReloadTheView();

        await Expect(ModelPicker).ToContainTextAsync(WorkbenchStrings.AssistantModelQuick);
    }

    [TestMethod]
    public async Task TheHistory_Should_OpenASampleChatAndStayOpenAfterAReload()
    {
        await OpenWorkbench(PageKey);

        await OpenHistory();

        await Press(HistoryRow(WorkbenchStrings.AssistantHistoryWeekly));

        await Expect(Title).ToHaveTextAsync(WorkbenchStrings.AssistantHistoryWeekly);
        await Expect(Messages.First).ToContainTextAsync(WorkbenchStrings.AssistantSalesPrompt);
        await Expect(SalesFigure).ToHaveTextAsync(new Regex(@"\d"));
        await Expect(History).ToHaveCountAsync(0);

        await ReloadTheView();

        await Expect(Title).ToHaveTextAsync(WorkbenchStrings.AssistantHistoryWeekly);
        await Expect(Messages).ToHaveCountAsync(2);

        await OpenHistory();

        await ReloadTheView();

        await Expect(History).ToBeVisibleAsync();
        await Expect(HistoryRow(WorkbenchStrings.AssistantHistoryWeekly)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task NewChat_Should_StartOverAndKeepTheOldOneInTheHistoryToComeBackTo()
    {
        await OpenWorkbench(PageKey);

        var question = $"Question {Guid.NewGuid():N}";

        await Prompt.FillAsync(question);
        await Press(Send);
        await ExpectTheReplyToFinish();

        await OpenHistory();

        await Expect(HistoryRow(question)).ToHaveAttributeAsync("aria-current", "true");

        await Press(History.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantNewChat, Exact = true }));

        await Expect(TheWelcome).ToBeVisibleAsync();
        await Expect(Title).ToHaveTextAsync(WorkbenchStrings.AssistantNewChat);
        await Expect(Messages).ToHaveCountAsync(0);

        await ReloadTheView();

        await Expect(TheWelcome).ToBeVisibleAsync();

        await OpenHistory();
        await Press(HistoryRow(question));

        await Expect(Title).ToHaveTextAsync(question);
        await Expect(Messages.First).ToContainTextAsync(question);
    }

    [TestMethod]
    public async Task DeletingAChat_Should_TakeItAwayForGood()
    {
        await OpenWorkbench(PageKey);

        await OpenHistory();
        await Press(HistoryRow(WorkbenchStrings.AssistantHistoryAutumn));
        await Expect(Title).ToHaveTextAsync(WorkbenchStrings.AssistantHistoryAutumn);

        await OpenHistory();
        await Press(History.GetByRole(AriaRole.Button, new() { Name = $"{WorkbenchStrings.AssistantDelete} {WorkbenchStrings.AssistantHistoryAutumn}", Exact = true }));

        await Expect(HistoryRow(WorkbenchStrings.AssistantHistoryAutumn)).ToHaveCountAsync(0);
        await Expect(TheWelcome).ToBeVisibleAsync();
        await Expect(Title).ToHaveTextAsync(WorkbenchStrings.AssistantNewChat);

        await ReloadTheView();

        await Expect(TheWelcome).ToBeVisibleAsync();

        await Expect(HistoryRow(WorkbenchStrings.AssistantHistoryWeekly)).ToBeVisibleAsync();
        await Expect(HistoryRow(WorkbenchStrings.AssistantHistoryAutumn)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AWideView_Should_ShowTheHistoryBesideTheChat()
    {
        await OpenWorkbench(PageKey, "?device=desktop-1536");

        await Expect(ViewButton(WorkbenchStrings.AssistantConversations)).Not.ToBeVisibleAsync();
        await Expect(HistoryRow(WorkbenchStrings.AssistantHistoryWeekly)).ToBeVisibleAsync();

        await Press(HistoryRow(WorkbenchStrings.AssistantHistoryTeam));

        await Expect(Title).ToHaveTextAsync(WorkbenchStrings.AssistantHistoryTeam);
        await Expect(HistoryRow(WorkbenchStrings.AssistantHistoryWeekly)).ToBeVisibleAsync();

        await ExpectNoSidewaysScroll();
    }

    [TestMethod]
    public async Task Mixed_Should_FailTheHistoryFirstAndThenShowAChatWhoseAnswerFailed()
    {
        await OpenWorkbench(PageKey, "?data=mixed");

        await Expect(Conversation).ToContainTextAsync(WorkbenchStrings.AssistantHistoryFailed);

        await Press(ViewButton(WorkbenchStrings.AssistantRetry));

        await Expect(TheWelcome).ToBeVisibleAsync();

        await OpenHistory();
        await Press(HistoryRow(WorkbenchStrings.AssistantHistoryWeekly));

        await Expect(Reply).ToContainTextAsync(WorkbenchStrings.AssistantAnswerFailed);

        await Press(Reply.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.AssistantRetry, Exact = true }));

        await Expect(SalesFigure).ToHaveTextAsync(new Regex(@"\d"));
    }
}
