//+:cnd:noEmit
using Bit.BlazorUI;
using Microsoft.Extensions.AI;
using Boilerplate.Shared.Features.Chatbot;
using static Boilerplate.Tests.Features.Chatbot.TestAiChatPanel;

namespace Boilerplate.Tests.Features.Chatbot;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class AiChatAnswersAndActsTests : AiChatPanelTestBase
{
    private const string ThemeQuestion = "please switch the app theme";
    private const string Preamble = "Let me switch it for you.";
    private const string ThemeAnswer = "Done, the theme is switched.";
    private const string ClearFilesQuestion = "the app keeps crashing, please fix it";
    private const string LongQuestion = "tell me everything you know";
    private const string MoveOnQuestion = "never mind, what can you do?";
    private const string MoveOnAnswer = "All kinds of things.";
    private const string PageQuestion = "take me to the page I need";

    private static readonly string[] followUpSuggestions = ["What else can you do?", "Take me to the settings page", "Change the language"];

    /// <summary>
    /// The chatbot acts on the app rather than only talking about it, with the model - and only the model - scripted: a
    /// tool it calls changes the user's screen, what it wrote before and after shows in order as one answer, its follow-up
    /// suggestions show and send what is tapped, and the next question is answered. A tool that changes something waits for
    /// the user's tap: declined or passed over, nothing happens; approved, it runs. An answer that did several such things
    /// shows them as steps, in the order they ran.
    /// </summary>
    [TestMethod]
    public async Task AiChatAnswersAndActs()
    {
        var cancellationToken = TestContext.CancellationToken;
        string? requestedTheme = null;

        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, conversation) => LastQuestion(conversation) switch
            {
                ThemeQuestion when ToolsRanSinceTheQuestion(conversation) => InPieces(ThemeAnswer),
                ThemeQuestion =>
                [
                    new(ChatRole.Assistant, Preamble),
                    .. ToolCalls(new FunctionCallContent("theme-call", AiChatProtocol.Tools.SetApplicationTheme, new Dictionary<string, object?> { ["theme"] = requestedTheme }),
                                 new FunctionCallContent("suggest-call", "ShowFollowUpSuggestions", new Dictionary<string, object?> { ["suggestions"] = new[] { followUpSuggestions[0], " ", followUpSuggestions[1], followUpSuggestions[2], "One too many" } }))
                ],
                ClearFilesQuestion when ToolsRanSinceTheQuestion(conversation) => InPieces("Okay."),
                // A call id per time it is asked, so each one's result can be told apart.
                ClearFilesQuestion => ToolCalls(new FunctionCallContent($"clear-files-{conversation.Count(message => message.Role == ChatRole.User && message.Text == ClearFilesQuestion)}", AiChatProtocol.Tools.ClearAppFiles)),
                MoveOnQuestion => InPieces(MoveOnAnswer),
                PageQuestion when ToolsRanSinceTheQuestion(conversation) => InPieces("Here it is."),
                PageQuestion => ToolCalls(new FunctionCallContent("open-page-call", AiChatProtocol.Tools.NavigateToPage, new Dictionary<string, object?> { ["pageUrl"] = PageUrls.PrivacyPolicy })),
                _ => InPieces($"The answer to '{LastQuestion(conversation)}'.")
            }
        };

        await using var server = new AppTestServer(Context);
        await server.Build(
            // The model, and only the model (See TestChatClient).
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            // Without a chat api key the agents aren't registered and the panel has nothing to talk to; the key is never used.
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        // ---- An answer that did several things shows them as its steps, in the order they ran; one thing stays a line ----
        await AssertAnswerSteps(server, chatClient);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Home).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        // Asks for the theme it isn't in, so the test sees a change rather than the theme the app already had.
        var html = Page.Locator("html");
        var darkTheme = await html.GetAttributeAsync("bit-theme-dark");
        var lightTheme = await html.GetAttributeAsync("bit-theme-light");
        var startedDark = await html.GetAttributeAsync("bit-theme") == darkTheme;
        requestedTheme = startedDark ? "light" : "dark";

        var panel = await OpenChatPanel();

        // ---- The model's tool changes the user's screen, and what it wrote before and after shows in order ----
        await SendChatMessage(panel, ThemeQuestion, chatClient);

        await Expect(html).ToHaveAttributeAsync("bit-theme", (startedDark ? lightTheme : darkTheme)!);
        await Expect(panel.GetByText(ThemeAnswer)).ToBeVisibleAsync();
        await Expect(panel.GetByText(Preamble)).ToBeVisibleAsync();

        Assert.IsLessThan((await panel.GetByText(ThemeAnswer).BoundingBoxAsync())!.Y, (await panel.GetByText(Preamble).BoundingBoxAsync())!.Y,
            "What the model wrote after the tool comes under what it wrote before it.");

        Assert.Contains(result => result?.Contains($"changed to {requestedTheme}", StringComparison.OrdinalIgnoreCase) is true, ToolResults(chatClient),
            "The tool reports a change only once the user's device made it, and that report goes back to the model.");

        // Only the words are the user's to read: the signature the answer carries never reaches the screen.
        foreach (var ofTheMetadata in new[] { "CfDJ8", "replaySignature" })
        {
            await Expect(panel).Not.ToContainTextAsync(ofTheMetadata);
        }

        // ---- The suggestions the model offered show under its answer, at most what fits, and the one tapped is sent ----
        foreach (var suggestion in followUpSuggestions)
        {
            await Expect(Suggestion(panel, suggestion)).ToBeVisibleAsync();
        }

        await Expect(Suggestion(panel, "One too many")).ToHaveCountAsync(0);

        var conversationsBefore = chatClient.ReceivedConversations.Count;

        await Suggestion(panel, followUpSuggestions[0]).ClickAsync();

        Assert.IsTrue(await WaitForServerToReceiveAMessage(chatClient, conversationsBefore, TimeSpan.FromSeconds(15)), "Tapping a suggestion sent nothing.");

        var afterTheTool = chatClient.ReceivedConversations[^1];

        Assert.AreEqual(followUpSuggestions[0], LastQuestion(afterTheTool), "The tapped suggestion is sent as the user's own words.");

        // The answer around the tool call is one turn of the model's own on the next question, with what it wrote on both sides.
        var replayed = afterTheTool.Where(message => message.Role == ChatRole.Assistant).ToArray();

        Assert.HasCount(1, replayed, $"Conversation: {Describe(afterTheTool)}");
        Assert.Contains(Preamble, replayed[0].Text);
        Assert.Contains(ThemeAnswer, replayed[0].Text);

        // Answered, after a question that took two round trips with the model: the first round trip ended neither the answer nor its stream.
        await Expect(panel.GetByText($"The answer to '{followUpSuggestions[0]}'.")).ToBeVisibleAsync();
        await Expect(Suggestion(panel, followUpSuggestions[1])).ToHaveCountAsync(0);

        var answers = panel.Locator("[data-message-id][data-role=assistant]");
        await Expect(answers).ToHaveCountAsync(2);

        // ---- With the panel closed, its button shows an answer on its way until it has come ----
        chatClient.PauseAfterFirstChunk = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await SendFollowUpMessage(panel, LongQuestion, chatClient);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();

        await Expect(panel).ToBeHiddenAsync();
        await Expect(Page.Locator(".open-panel-button.answering")).ToBeVisibleAsync();

        chatClient.PauseAfterFirstChunk.SetResult();

        await Expect(Page.Locator(".open-panel-button.answering")).ToHaveCountAsync(0);

        panel = await OpenChatPanel();

        await Expect(panel.GetByText($"The answer to '{LongQuestion}'.")).ToBeVisibleAsync();

        // ---- Clearing the app's files waits for the user's tap, through closing the panel, and declined clears nothing ----
        await SendFollowUpMessage(panel, ClearFilesQuestion, chatClient);

        // What clearing does is the app's own words, never the model's.
        await Expect(panel.GetByText(AppStrings.AiChatApprovalClearAppFilesRestart)).ToBeVisibleAsync();
        await Expect(panel.GetByText($"{AppStrings.AiChatApprovalClearAppFilesApprove}: {AppStrings.AiChatApprovalWaiting}", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Approve(panel)).ToBeVisibleAsync();

        await panel.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();

        await Expect(panel).ToBeHiddenAsync();
        await Expect(Page.Locator(".open-panel-button.needs-answer")).ToBeVisibleAsync();

        panel = await OpenChatPanel();

        await Decline(panel).ClickAsync();

        await Expect(Approve(panel)).ToHaveCountAsync(0);
        await Expect(Page.Locator(".open-panel-button.needs-answer")).ToHaveCountAsync(0);
        Assert.Contains("declined", await ToolResult(chatClient, "clear-files-1"), StringComparison.OrdinalIgnoreCase, "The model is told the user declined.");

        // The user reads that in their own language, never the note the model got.
        await Expect(panel.GetByText(string.Format(AppStrings.AiChatToolDeclined, AppStrings.AiChatApprovalClearAppFilesApprove), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(panel).Not.ToContainTextAsync("nothing was cleared");

        // The decision is kept with the conversation, so the question isn't asked again after a reload.
        await WaitUntilKeptOnTheDevice("Okay.");
        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });

        panel = await OpenChatPanel();

        await Expect(panel.GetByText(ClearFilesQuestion)).ToBeVisibleAsync();
        await Expect(Approve(panel)).ToHaveCountAsync(0);

        // ---- Asked again, and passed over for another question: nothing is cleared, and the stopped answer isn't the model's ----
        await SendChatMessageAfterAReload(panel, ClearFilesQuestion, chatClient);
        await Expect(Approve(panel)).ToBeVisibleAsync();

        await SendFollowUpMessage(panel, MoveOnQuestion, chatClient);

        await Expect(panel.GetByText(MoveOnAnswer)).ToBeVisibleAsync();
        await Expect(Approve(panel)).ToHaveCountAsync(0);
        await Expect(Page.Locator(".open-panel-button.needs-answer")).ToHaveCountAsync(0);

        var afterMovingOn = chatClient.ReceivedConversations[^1];
        var askedAgainAt = Array.FindLastIndex(afterMovingOn, message => message.Role == ChatRole.User && message.Text == ClearFilesQuestion);

        Assert.DoesNotContain(message => message.Role == ChatRole.Assistant, afterMovingOn[(askedAgainAt + 1)..],
            $"The answer stopped while it waited on the user is not the model's to read. Conversation: {Describe(afterMovingOn)}");

        // ---- A page of the app opens beside the conversation ----
        await SendFollowUpMessage(panel, PageQuestion, chatClient);

        await Expect(Page).ToHaveURLAsync(new Uri(server.WebAppAddress, PageUrls.PrivacyPolicy).ToString());
        Assert.AreEqual("Navigation completed", await ToolResult(chatClient, "open-page-call"));
        await Expect(panel.GetByText("Here it is.")).ToBeVisibleAsync();

        // ---- Approved, the conversation is deleted from the device and the app restarts ----
        await SendFollowUpMessage(panel, ClearFilesQuestion, chatClient);
        await Expect(Approve(panel)).ToBeVisibleAsync();

        var appUrl = Page.Url;
        await Eventually(async () => await StoredConversationLength() > 0, "Control: the conversation has to be on the device for clearing to remove it.");

        // Set on the page about to be cleared, so the app restarting shows as the flag going missing.
        await Page.EvaluateAsync("() => window.beforeClearingTheAppFiles = true");

        await Approve(panel).ClickAsync();

        Assert.Contains("approved", await ToolResult(chatClient, "clear-files-3"), StringComparison.OrdinalIgnoreCase, "The model is told the user approved.");

        await Eventually(() => Page.EvaluateAsync<bool>("""
            async () => window.beforeClearingTheAppFiles !== true
                        || (await indexedDB.databases()).every(database => database.name !== 'ai-chat-conversation')
            """), "Nothing was cleared: the conversation's database is still there, and the app never restarted.");

        // The app may be restarting itself, which aborts a navigation of the test's own.
        await Eventually(async () =>
        {
            await Page.GotoAsync(appUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });
            return true;
        }, "The app could not be opened again after its files were cleared.");

        Assert.AreEqual(0, await StoredConversationLength(), "The conversation is still on the device after the app's files were cleared.");
    }

    /// <summary>
    /// Both calls are made with arguments their tools turn down before reaching a device (no such theme, a page on
    /// another site), so each step ends at once with no browser on the other end.
    /// </summary>
    private async Task AssertAnswerSteps(AppTestServer server, TestChatClient chatClient)
    {
        var scriptOfThePanel = chatClient.StreamingUpdates;

        chatClient.StreamingUpdates = (_, conversation) => (LastQuestion(conversation), conversation.SelectMany(message => message.Contents.OfType<FunctionResultContent>()).Count()) switch
        {
            ("make it purple and open example.com", 0) => ToolCalls(new FunctionCallContent("theme-call", AiChatProtocol.Tools.SetApplicationTheme, new Dictionary<string, object?> { ["theme"] = "purple" })),
            ("make it purple and open example.com", 1) => ToolCalls(new FunctionCallContent("page-call", AiChatProtocol.Tools.NavigateToPage, new Dictionary<string, object?> { ["pageUrl"] = "https://example.com/elsewhere" })),
            // An id of its own, as a real model gives every call: the panel finds a call's line by its id, in the whole conversation.
            ("make it purple", 0) => ToolCalls(new FunctionCallContent("another-theme-call", AiChatProtocol.Tools.SetApplicationTheme, new Dictionary<string, object?> { ["theme"] = "purple" })),
            _ => InPieces("I couldn't do that.")
        };

        try
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);
            var localizer = scope.ServiceProvider.GetRequiredService<IStringLocalizer<AppStrings>>();

            await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User);

            var twoThings = await panel.Ask("make it purple and open example.com", cancellationToken: TestContext.CancellationToken);

            Assert.IsNotNull(twoThings.Run, "An answer that did two things shows them as its steps.");
            Assert.AreEqual(BitAiAgentRunStatus.Completed, twoThings.Run.Status, "The steps end with the answer.");
            // A step's id is its call's, which is how the panel knows which lines the steps stand in for.
            Assert.AreSequenceEqual(["theme-call", "page-call"], twoThings.Run.Steps.Select(step => step.StepId), "Each call is a step of its own, in the order they ran.");
            Assert.AreSequenceEqual([localizer[nameof(AppStrings.AiChatToolThemeChange)].Value, localizer[nameof(AppStrings.AiChatToolNavigation)].Value],
                twoThings.Run.Steps.Select(step => step.Title), "A step is titled the way the panel titles its call's line.");
            Assert.IsTrue(twoThings.Run.Steps.All(step => step.Status is BitAiAgentStepStatus.Completed), "Each step ends with its call.");

            var oneThing = await panel.Ask("make it purple", cancellationToken: TestContext.CancellationToken);

            Assert.IsNull(oneThing.Run, "A single thing done stays a line rather than a timeline of one step.");
            Assert.HasCount(1, oneThing.PartsOf<BitAiToolCallPart>());

            // ---- An address the model made up opens nothing, and it is told so ----
            Assert.StartsWith("Nothing was opened", await OpenPage("/cart"));

            // No tab is on the other end, so the app's own pages get as far as failing to reach one.
            string[] pagesOfTheApp =
            [
                $"{PageUrls.About}/?from=chat",
                $"/fa-IR{PageUrls.Settings}",
                //#if (module == "Sales")
                $"{PageUrls.Product}/10001",
                //#endif
                PageUrls.Home
            ];

            foreach (var pageOfTheApp in pagesOfTheApp)
            {
                Assert.AreEqual("Navigation failed", await OpenPage(pageOfTheApp), pageOfTheApp);
            }

            async Task<string?> OpenPage(string pageUrl)
            {
                chatClient.StreamingUpdates = (_, conversation) => conversation.Any(message => message.Contents.OfType<FunctionResultContent>().Any(result => result.CallId == pageUrl))
                    ? InPieces("Done.")
                    : ToolCalls(new FunctionCallContent(pageUrl, AiChatProtocol.Tools.NavigateToPage, new Dictionary<string, object?> { ["pageUrl"] = pageUrl }));

                await panel.Ask($"open {pageUrl}", cancellationToken: TestContext.CancellationToken);

                return await ToolResult(chatClient, pageUrl);
            }
        }
        finally
        {
            chatClient.StreamingUpdates = scriptOfThePanel;
        }
    }

    /// <summary>Right after a reload a message can beat the hub connection, so it is sent again - without the base's clearing.</summary>
    private async Task SendChatMessageAfterAReload(ILocator panel, string message, TestChatClient chatClient)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var conversationsBefore = chatClient.ReceivedConversations.Count;

            await Send(panel, message);

            if (await WaitForServerToReceiveAMessage(chatClient, conversationsBefore, TimeSpan.FromSeconds(15)))
                return;
        }

        throw new AssertFailedException($"'{message}' never reached the server.");
    }

    private static ILocator Suggestion(ILocator panel, string text) => panel.GetByRole(AriaRole.Button, new() { Name = text, Exact = true });

    private static ILocator Approve(ILocator panel) => panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatApprovalApprove, Exact = true });

    private static ILocator Decline(ILocator panel) => panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatApprovalDecline, Exact = true });

    /// <summary>An answer as a real model streams it: in pieces, splitting words.</summary>
    private static ChatResponseUpdate[] InPieces(string answer) => [.. answer.Chunk(7).Select(piece => new ChatResponseUpdate(ChatRole.Assistant, new string(piece)))];

    private static ChatResponseUpdate[] ToolCalls(params FunctionCallContent[] calls) =>
        [new ChatResponseUpdate(ChatRole.Assistant, (IList<AIContent>)[.. calls]) { FinishReason = ChatFinishReason.ToolCalls }];

    private static string LastQuestion(ChatMessage[] conversation) => conversation.Last(message => message.Role == ChatRole.User).Text;

    /// <summary>This turn's tools have run, so the scripted model answers, like a real one.</summary>
    private static bool ToolsRanSinceTheQuestion(ChatMessage[] conversation) =>
        conversation.AsEnumerable().Reverse().TakeWhile(message => message.Role != ChatRole.User).SelectMany(message => message.Contents).OfType<FunctionResultContent>().Any();

    private static string?[] ToolResults(TestChatClient chatClient) => [.. chatClient.ReceivedConversations
        .SelectMany(conversation => conversation)
        .SelectMany(message => message.Contents)
        .OfType<FunctionResultContent>()
        .Select(result => result.Result?.ToString())];

    /// <summary>What a tool call told the model, once the model has been told.</summary>
    private async Task<string> ToolResult(TestChatClient chatClient, string callId)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);

        while (DateTimeOffset.UtcNow < deadline)
        {
            var result = chatClient.ReceivedConversations
                                   .SelectMany(conversation => conversation)
                                   .SelectMany(message => message.Contents)
                                   .OfType<FunctionResultContent>()
                                   .FirstOrDefault(content => content.CallId == callId);

            if (result is not null)
                return result.Result?.ToString() ?? string.Empty;

            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }

        throw new AssertFailedException($"The model was never told what the '{callId}' tool call did.");
    }

    /// <summary>Polls against a deadline, trying again when the page's own navigation interrupts a check.</summary>
    private async Task Eventually(Func<Task<bool>> check, string failure)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);

        while (DateTimeOffset.UtcNow < deadline)
        {
            try
            {
                if (await check()) return;
            }
            catch (PlaywrightException)
            {
                // The page is being replaced.
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }

        throw new AssertFailedException(failure);
    }

    /// <summary>How many conversations the panel keeps on this device - one at most (See AppAiChat.razor.History.cs).</summary>
    private Task<int> StoredConversationLength()
    {
        return Page.EvaluateAsync<int>("""
            async () => {
                // Opening one that isn't there would create it, without the stores the app gives it.
                if ((await indexedDB.databases()).every(database => database.name !== 'ai-chat-conversation')) return 0;

                const db = await new Promise((resolve, reject) => {
                    const request = indexedDB.open('ai-chat-conversation');
                    request.onsuccess = () => resolve(request.result);
                    request.onerror = () => reject(request.error);
                });

                try {
                    if (db.objectStoreNames.contains('conversation') === false) return 0;

                    return await new Promise((resolve, reject) => {
                        const request = db.transaction('conversation').objectStore('conversation').count();
                        request.onsuccess = () => resolve(request.result);
                        request.onerror = () => reject(request.error);
                    });
                } finally {
                    db.close();
                }
            }
            """);
    }
}
