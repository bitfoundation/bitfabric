using Microsoft.Extensions.AI;
using Boilerplate.Server.Api.Infrastructure.SignalR;

namespace Boilerplate.Tests.Features.Chatbot;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class AiChatProductCardsTests : AiChatPanelTestBase
{
    private const string GiftQuestion = "show me a gift for a kitchen";
    private const string GiftAnswer = "Both are stoneware; the first one comes with saucers.";
    private const string LaterAnswer = "It serves four.";
    private const string AllProductsQuestion = "show me all your products";

    /// <summary>
    /// The model picks products by id only, and the cards show the store's own data: the products that exist, once each, numbered
    /// in the model's order, above the answer that talks about them. Asking about a product on its card is the next question,
    /// the model knows what the cards showed as its own words - after a reload too - and on a phone no more than six show,
    /// and opening one closes the panel over it.
    /// </summary>
    [TestMethod]
    public async Task AiChatProductCards()
    {
        var cancellationToken = TestContext.CancellationToken;
        int[] allProducts = [10001, 10002, 10003, 10004, 10005, 10006, 10007, 10008];

        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, conversation) => (LastQuestion(conversation), ToolsRanSinceTheQuestion(conversation)) switch
            {
                (GiftQuestion, true) => Answer(GiftAnswer),
                (GiftQuestion, false) => ToolCalls(
                    ShowProducts("show-products", "Gifts for a kitchen",
                                 new(10001, ["Serves four", " ", "Stoneware", "Dishwasher safe", "One too many"]),
                                 new(99999, ["A product that doesn't exist"]),
                                 new(10001, ["The same product again"]),
                                 new(10003, null)),
                    new FunctionCallContent("show-suggestions", "ShowFollowUpSuggestions", new Dictionary<string, object?> { ["suggestions"] = new[] { "Which one is cheaper?" } })),
                (AllProductsQuestion, true) => Answer("Here are our products."),
                (AllProductsQuestion, false) => ToolCalls(ShowProducts("show-all-products", "All products", [.. allProducts.Select(id => new AppChatbot.ProductToShow(id, null))])),
                _ => Answer(LaterAnswer)
            }
        };

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            // Without a chat api key the agents aren't registered; the key is never used.
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Home).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        var panel = await OpenChatPanel();

        await SendChatMessage(panel, GiftQuestion, chatClient);

        // ---- The products that exist, once each, in the model's order, the first leading, with at most three of its highlights ----
        var cards = panel.Locator(".products .product");

        await Expect(panel.Locator(".products .product-name")).ToHaveTextAsync(["1. Stoneware cup set", "2. Blue glaze plates"]);
        await Expect(cards.Nth(0)).ToContainTextAsync("Dishwasher safe");
        await Expect(cards.Nth(0)).Not.ToContainTextAsync("One too many");
        await Expect(cards.Nth(0)).Not.ToContainTextAsync("The same product again");

        // ---- Above the answer of their turn, with its suggestions under it ----
        await Expect(panel.GetByText(GiftAnswer)).ToBeVisibleAsync();

        Assert.IsLessThan((await panel.GetByText(GiftAnswer).BoundingBoxAsync())!.Y, (await panel.Locator(".products").First.BoundingBoxAsync())!.Y,
            "The cards come before the answer of their turn.");

        await Expect(panel.GetByRole(AriaRole.Button, new() { Name = "Which one is cheaper?", Exact = true })).ToBeVisibleAsync();

        // The model is told which page each numbered card opens, so "open the second one" has one to open.
        Assert.Contains($"2. [Blue glaze plates]({PageUrls.Product}/10003)", await ToolResult(chatClient, "show-products"));

        // ---- Asking about a product on its card is the user's next question, and the model reads the cards as its own words ----
        var conversationsBefore = chatClient.ReceivedConversations.Count;

        await cards.Nth(0).GetByRole(AriaRole.Button, new() { Name = "Ask" }).ClickAsync();

        Assert.IsTrue(await WaitForServerToReceiveAMessage(chatClient, conversationsBefore, TimeSpan.FromSeconds(15)), "Asking about a product on its card sent nothing.");
        Assert.AreEqual("Tell me more about the Stoneware cup set", LastQuestion(chatClient.ReceivedConversations[^1]));
        AssertShownTheCardsAsTheAssistants(chatClient.ReceivedConversations[^1]);

        await Expect(panel.GetByText(LaterAnswer)).ToBeVisibleAsync();

        // ---- Reloaded, the cards come off the device, and the new connection believes them by their signature only ----
        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        panel = await OpenChatPanel();

        await Expect(panel.Locator(".products .product-name")).ToHaveTextAsync(["1. Stoneware cup set", "2. Blue glaze plates"]);
        await Expect(panel.GetByText(LaterAnswer)).ToBeVisibleAsync();

        await SendChatMessageAfterAReload(panel, "and the other one?", chatClient);
        AssertShownTheCardsAsTheAssistants(chatClient.ReceivedConversations[^1]);

        // ---- On a phone, six products at most, and the one opened from its card shows over the panel ----
        await Page.SetViewportSizeAsync(400, 800);

        await SendFollowUpMessage(panel, AllProductsQuestion, chatClient);

        var allProductsCards = panel.Locator(".products").Last.Locator(".product-name");
        await Expect(allProductsCards).ToHaveCountAsync(6);

        var firstProduct = panel.Locator(".products").Last.GetByRole(AriaRole.Link, new() { Name = "1. Stoneware cup set", Exact = true });

        await firstProduct.FocusAsync();
        await firstProduct.PressAsync("Enter");

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Product}/10001$"));
        await Expect(panel).ToBeHiddenAsync();
    }

    /// <summary>What a shopper types in the store's search box is a question for the assistant, which finds products by what they are for.</summary>
    [TestMethod]
    public async Task ASearchOnTheStoresHome_Should_AskTheAssistant()
    {
        var chatClient = new TestChatClient { StreamingUpdates = (_, _) => Answer(GiftAnswer) };

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Home).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var searchBox = Page.GetByRole(AriaRole.Searchbox, new() { Name = AppStrings.SearchProducts, Exact = true });
        await searchBox.FillAsync(GiftQuestion);
        await searchBox.PressAsync("Enter");

        var panel = Page.Locator(".panel-cnt");
        await Expect(panel.GetByText(GiftQuestion, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(panel.GetByText(GiftAnswer)).ToBeVisibleAsync();
        Assert.AreEqual(GiftQuestion, LastQuestion(chatClient.ReceivedConversations[^1]));
        await Expect(searchBox).ToHaveValueAsync("");
    }

    /// <summary>With nothing typed there is nothing to ask, so the assistant opens on its suggestions and no message goes out in the shopper's name.</summary>
    [TestMethod]
    public async Task AskingTheAssistantWithAnEmptyBox_Should_OnlyOpenTheChat()
    {
        var chatClient = new TestChatClient { StreamingUpdates = (_, _) => Answer(GiftAnswer) };

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Home).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.Locator(".hero").GetByRole(AriaRole.Button, new() { NameRegex = new("^Ask ") }).ClickAsync();

        var panel = Page.Locator(".panel-cnt");
        await Expect(panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatPanelPrompt3 })).ToBeVisibleAsync();
        Assert.IsFalse(await WaitForServerToReceiveAMessage(chatClient, conversationsBefore: 0, TimeSpan.FromSeconds(3)), "Opening the assistant asked it something.");
    }

    /// <summary>Each call carries an id of its own, as a model's do: the panel keeps the cards it loaded by their call.</summary>
    private static FunctionCallContent ShowProducts(string callId, string title, params AppChatbot.ProductToShow[] products) =>
        new(callId, "ShowProducts", new Dictionary<string, object?> { ["title"] = title, ["products"] = products });

    /// <summary>What the cards showed, in their order and with their links, is the assistant's own message.</summary>
    private static void AssertShownTheCardsAsTheAssistants(ChatMessage[] conversation)
    {
        Assert.Contains(message => message.Role == ChatRole.Assistant
                                   && message.Text.Contains($"1. [Stoneware cup set]({PageUrls.Product}/10001)", StringComparison.Ordinal)
                                   && message.Text.Contains($"2. [Blue glaze plates]({PageUrls.Product}/10003)", StringComparison.Ordinal),
                        conversation,
                        $"The model is shown what the cards showed, as its own. Conversation: {string.Join(" | ", conversation.Select(message => $"{message.Role}: '{message.Text}'"))}");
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

    private static ChatResponseUpdate[] Answer(string text) => [new ChatResponseUpdate(ChatRole.Assistant, text)];

    private static ChatResponseUpdate[] ToolCalls(params FunctionCallContent[] calls) =>
        [new ChatResponseUpdate(ChatRole.Assistant, (IList<AIContent>)[.. calls]) { FinishReason = ChatFinishReason.ToolCalls }];

    private static string LastQuestion(ChatMessage[] conversation) => conversation.Last(message => message.Role == ChatRole.User).Text;

    private static bool ToolsRanSinceTheQuestion(ChatMessage[] conversation) =>
        conversation.AsEnumerable().Reverse().TakeWhile(message => message.Role != ChatRole.User).SelectMany(message => message.Contents).OfType<FunctionResultContent>().Any();
}
