using Microsoft.Extensions.AI;

namespace Boilerplate.Tests.Features.Chatbot;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class AiChatKeepsTheConversationTests : AiChatPanelTestBase
{
    private const string LongStoryQuestion = "tell me a long story";
    private const string ContactQuestion = "I still can't sign in";
    private const string ContactSummary = "The user can't sign in.";
    private const string ContactAnswer = "Please leave your contact details in the form.";
    private const string CultureQuestion = "please change the app language to Persian";

    /// <summary>fa-IR: another culture than the default, and right-to-left.</summary>
    private const int PersianLcid = 1065;

    /// <summary>
    /// The conversation is kept on the device, so it outlives what rebuilds the panel. A signed-in user is greeted by name
    /// on a fresh load; a long answer scrolls within the transcript on a phone and a desktop, keeping the message box in
    /// reach; the contact form the chatbot shows comes back after a reload still to be sent, the model knowing it showed
    /// it, and once sent stays sent; and a change of language, which rebuilds the whole app, leaves the conversation there.
    /// </summary>
    [TestMethod]
    public async Task AiChatKeepsTheConversation()
    {
        var cancellationToken = TestContext.CancellationToken;

        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, conversation) => (LastQuestion(conversation), ToolsRanSinceTheQuestion(conversation)) switch
            {
                (LongStoryQuestion, _) => Answer(string.Join("\n\n", Enumerable.Range(1, 40).Select(line => $"Line {line} of a long answer."))),
                (ContactQuestion, false) => ToolCalls(new FunctionCallContent("follow-up", "RequestHumanFollowUp", new Dictionary<string, object?> { ["conversationSummary"] = ContactSummary })),
                (ContactQuestion, true) => Answer(ContactAnswer),
                (CultureQuestion, false) => ToolCalls(new FunctionCallContent("culture-call", "SetApplicationCulture", new Dictionary<string, object?> { ["cultureLcid"] = PersianLcid })),
                (CultureQuestion, true) => Answer("Done, the language is changed."),
                _ => Answer("You're welcome.")
            }
        };

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            // Without a chat api key the agents aren't registered; the key is never used.
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        // ---- A signed-in user is greeted by name, on a fresh load where the panel renders before her profile arrives ----
        var user = await TestUser.Create(server, cancellationToken);
        await user.SignIn(Page, server);

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });

        var panel = await OpenChatPanel();

        // Her display name, which is her e-mail while she has given no name.
        await Expect(panel).ToContainTextAsync(user.Email);

        // ---- A long answer scrolls within the transcript, rather than give the panel a second scrollbar that moves the message box away ----
        await SendChatMessage(panel, LongStoryQuestion, chatClient);
        await Expect(panel.GetByText("Line 40 of a long answer.")).ToBeAttachedAsync();

        foreach (var (width, height) in new[] { (360, 780), (1280, 800) })
        {
            await Page.SetViewportSizeAsync(width, height);

            if (await panel.IsVisibleAsync() is false)
            {
                panel = await OpenChatPanel();
            }

            Assert.AreEqual(string.Empty, await OverflowOfThePanelsBody(panel), $"At {width}x{height} the panel's body scrolls around the transcript, which scrolls on its own.");
            Assert.IsTrue(await TheTranscriptScrolls(panel), $"At {width}x{height} the transcript should be what scrolls a conversation longer than the panel.");
        }

        // ---- The contact form nobody sent comes back after a reload still to be sent ----
        await SendFollowUpMessage(panel, ContactQuestion, chatClient);

        await Expect(SendTheForm(panel)).ToBeVisibleAsync();
        await Expect(panel.GetByText(ContactAnswer)).ToBeVisibleAsync();
        await WaitUntilKeptOnTheDevice(ContactAnswer);

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        panel = await OpenChatPanel();

        await Expect(panel.GetByText(LongStoryQuestion)).ToBeVisibleAsync();
        await Expect(panel.GetByText(ContactAnswer)).ToBeVisibleAsync();
        await Expect(SendTheForm(panel)).ToBeVisibleAsync();

        // The model is told it showed the form, along with what it wrote, so it doesn't offer another.
        await SendChatMessageAfterAReload(panel, "thanks", chatClient);

        var withTheForm = chatClient.ReceivedConversations[^1].Single(message => message.Role == ChatRole.Assistant && message.Text?.Contains(ContactAnswer, StringComparison.Ordinal) is true);
        Assert.Contains(ContactSummary, withTheForm.Text, $"The model reads only the words around the form: '{withTheForm.Text}'.");

        // ---- Sent - signed in, she is reached at her account - it stays sent after a reload, rather than ask again ----
        await SendTheForm(panel).ClickAsync();
        await Expect(SentMessage(panel)).ToBeVisibleAsync();
        var sent = await SentMessage(panel).InnerTextAsync();

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        panel = await OpenChatPanel();

        await Expect(SentMessage(panel)).ToHaveTextAsync(sent);
        await Expect(SendTheForm(panel)).ToHaveCountAsync(0);

        // The model is told the code, so she can ask about the request without typing it.
        await SendChatMessageAfterAReload(panel, "has anyone answered?", chatClient);
        var code = Regex.Match(sent, "[A-Z2-9]{3}-[A-Z2-9]{3}").Value;
        Assert.IsNotEmpty(code);
        Assert.Contains($"{{{{SupportRequestCodes}}}}: \"{code}\"", string.Join("\n", chatClient.ReceivedConversations[^1].Where(message => message.Role == ChatRole.System).Select(message => message.Text)));

        // ---- A change of language rebuilds the whole app, and the panel that reads the conversation back still has it ----
        // Only where there is another culture to be in.
        if (CultureInfoManager.InvariantGlobalization)
            return;

        await SendChatMessageAfterAReload(panel, CultureQuestion, chatClient);

        // The soft restart, observed: the culture reaches the document only after the tool ran and the app was rebuilt.
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("lang", "fa-IR");

        // Reloaded rather than reopened, so what shows came off the device - on a fresh page, where her identity arrives late.
        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        panel = await OpenChatPanel();

        await Expect(panel.GetByText(LongStoryQuestion)).ToBeVisibleAsync();
        await Expect(panel.GetByText(ContactAnswer)).ToBeVisibleAsync();
    }

    /// <summary>What stands in the form's place once it's sent, with the request's code.</summary>
    private static ILocator SentMessage(ILocator panel) => panel.GetByText(new Regex(Regex.Escape(AppStrings.AiChatHumanFollowUpSent).Replace("\\{0}", "[A-Z2-9]{3}-[A-Z2-9]{3}")));

    /// <summary>The contact form's own Send, not the message box's.</summary>
    private static ILocator SendTheForm(ILocator panel) => panel.Locator("form").GetByRole(AriaRole.Button, new() { Name = AppStrings.Send, Exact = true });

    /// <summary>How far the panel's body could be scrolled, and what of it sticks out, so a failure says what to fix.</summary>
    private static Task<string> OverflowOfThePanelsBody(ILocator panel) => panel.Locator(".panel-body").EvaluateAsync<string>("""
        body => {
            const extra = body.scrollHeight - body.clientHeight;
            if (extra <= 1) return '';
            const bottom = body.getBoundingClientRect().bottom;
            const culprits = [...body.querySelectorAll('*')]
                .filter(element => element.getBoundingClientRect().bottom > bottom + 1)
                .map(element => `${element.tagName.toLowerCase()}.${[...element.classList].join('.')} (+${Math.round(element.getBoundingClientRect().bottom - bottom)}px)`);
            return `${extra}px: ${culprits.join(', ')}`;
        }
        """);

    private static Task<bool> TheTranscriptScrolls(ILocator panel) => panel.Locator("[data-message-id]").Last.EvaluateAsync<bool>("""
        message => {
            for (let element = message.parentElement; element; element = element.parentElement) {
                const overflowY = getComputedStyle(element).overflowY;
                if (overflowY === 'auto' || overflowY === 'scroll') return element.scrollHeight > element.clientHeight;
            }
            return false;
        }
        """);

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

    private static ChatResponseUpdate[] Answer(string text) => [new ChatResponseUpdate(ChatRole.Assistant, text)];

    private static ChatResponseUpdate[] ToolCalls(params FunctionCallContent[] calls) =>
        [new ChatResponseUpdate(ChatRole.Assistant, (IList<AIContent>)[.. calls]) { FinishReason = ChatFinishReason.ToolCalls }];

    private static string LastQuestion(ChatMessage[] conversation) => conversation.Last(message => message.Role == ChatRole.User).Text;

    private static bool ToolsRanSinceTheQuestion(ChatMessage[] conversation) =>
        conversation.AsEnumerable().Reverse().TakeWhile(message => message.Role != ChatRole.User).SelectMany(message => message.Contents).OfType<FunctionResultContent>().Any();
}
