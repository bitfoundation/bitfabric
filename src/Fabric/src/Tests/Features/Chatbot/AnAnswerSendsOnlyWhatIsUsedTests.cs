using Bit.BlazorUI;
using Bit.Fabric.Shared.Features.Chatbot;
using Microsoft.Extensions.AI;
using static Bit.Fabric.Tests.Features.Chatbot.TestAiChatPanel;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>The model is asked no more often, and the browser given no more, than an answer uses.</summary>
[TestClass]
public class AnAnswerSendsOnlyWhatIsUsedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>Each round sends the whole prompt and conversation again.</summary>
    [TestMethod]
    public async Task AnAnswerWithItsSuggestions_Should_AskTheModelOnce()
    {
        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, conversation) => Question(conversation) switch
            {
                "answered at once" => [Text("Two days."), Suggestions()],
                "suggestions first" when Round(conversation) is 0 => [Suggestions()],
                "looked up first" when Round(conversation) is 0 => [Text("Let me look."), Call(AiChatProtocol.Tools.GetAppPages), Suggestions()],
                "looked up first" when Round(conversation) is 1 => [Text("On the about page."), Suggestions()],
                _ => [Text("Two days.")]
            }
        };

        await using var server = BuildServerWith(chatClient);
        await server.Start(TestContext.CancellationToken);

        Assert.AreEqual(1, await RoundsOf("answered at once", "Two days."), "The answer is written, so another round has nothing left to say.");
        Assert.AreEqual(2, await RoundsOf("suggestions first", "Two days."), "The suggestions came first, and the answer is still to be written.");
        Assert.AreEqual(2, await RoundsOf("looked up first", "Let me look.\n\nOn the about page."), "What was looked up is still to be answered from.");

        async Task<int> RoundsOf(string question, string expected)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);
            await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User);

            var before = chatClient.ReceivedConversations.Count;
            var answer = await panel.Ask(question, cancellationToken: TestContext.CancellationToken);

            Assert.AreEqual(BitAiMessageStatus.Complete, answer.Status);
            Assert.AreEqual(expected, Extra(answer, AiChatProtocol.Answer));
            Assert.AreSequenceEqual(suggestions, answer.FollowUps!);

            return chatClient.ReceivedConversations.Count - before;
        }
    }

    /// <summary>The panel keeps the conversation on the device and sends it back with each question.</summary>
    [TestMethod]
    public async Task WhatAToolTellsTheModel_Should_NotReachThePanel()
    {
        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, conversation) => Round(conversation) is 0
                ? [Call(AiChatProtocol.Tools.GetAppPages), Call(AiChatProtocol.Tools.GetCurrentDateTime, new() { ["timeZoneId"] = "UTC" })]
                : [Text("On the about page.")]
        };

        await using var server = BuildServerWith(chatClient);
        await server.Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);
        await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User);

        var answer = await panel.Ask("Where do I read about it?", cancellationToken: TestContext.CancellationToken);

        var told = chatClient.ReceivedConversations[^1].SelectMany(message => message.Contents).OfType<FunctionResultContent>().Select(result => result.Result?.ToString()).ToArray();
        Assert.HasCount(2, told);
        Assert.Contains(PageUrls.About, told[0]!, "The model reads the pages.");

        var calls = answer.Parts.OfType<BitAiToolCallPart>().ToArray();
        Assert.HasCount(2, calls);

        foreach (var call in calls)
        {
            Assert.AreEqual(BitAiToolCallStatus.Completed, call.Status);
            Assert.AreEqual("", call.Result!.Text ?? "", $"The panel would keep what {call.ToolName} told the model.");
        }
    }

    /// <summary>A tool a team adds has no text at first, and its name in the code tells the user nothing.</summary>
    [TestMethod]
    [TestCategory("FastTest")]
    public void AToolWithoutAText_Should_ShowNothing()
    {
        Assert.IsFalse(AiChatProtocol.Tools.IsStep("LookUpAnOrder"));
        Assert.IsTrue(AiChatProtocol.Tools.IsStep(AiChatProtocol.Tools.NavigateToPage));
    }

    [TestMethod]
    public async Task AProviderOverItsLimit_Should_BeAskedAgainWithAPause()
    {
        List<long> askedAt = [];

        await using var server = new AppTestServer();
        await server.Build(
            configureTestApiAppServices: services => services.AddHttpClient("AI").ConfigurePrimaryHttpMessageHandler(() => new OverItsLimit(askedAt)),
            configureTestConfiguration: configuration =>
            {
                configuration["AI:Anthropic:ChatApiKey"] = null;
                configuration["AI:OpenAI:ChatApiKey"] = "fake-key";
            }).Start(TestContext.CancellationToken);

        await Assert.ThrowsAsync<System.ClientModel.ClientResultException>(() => server.ApiApp.Services.GetRequiredService<IChatClient>()
            .GetResponseAsync("Does it work offline?", cancellationToken: TestContext.CancellationToken));

        Assert.HasCount(3, askedAt);
        Assert.IsGreaterThan(TimeSpan.FromMilliseconds(500), TimeProvider.System.GetElapsedTime(askedAt[0], askedAt[1]));
        Assert.IsGreaterThan(TimeSpan.FromMilliseconds(500), TimeProvider.System.GetElapsedTime(askedAt[1], askedAt[2]));
    }

    private static readonly string[] suggestions = ["Track my order", "Change the address", "Cancel it"];

    private static string Question(ChatMessage[] conversation) => conversation.Last(message => message.Role == ChatRole.User).Text;

    private static int Round(ChatMessage[] conversation) => conversation.Count(message => message.Role == ChatRole.Tool);

    private static ChatResponseUpdate Text(string text) => new(ChatRole.Assistant, text);

    private static ChatResponseUpdate Suggestions() => Call(AiChatProtocol.Tools.ShowFollowUpSuggestions, new() { ["suggestions"] = suggestions });

    private static ChatResponseUpdate Call(string toolName, Dictionary<string, object?>? arguments = null) =>
        new(ChatRole.Assistant, (IList<AIContent>)[new FunctionCallContent(Guid.NewGuid().ToString(), toolName, arguments ?? [])]) { FinishReason = ChatFinishReason.ToolCalls };

    private sealed class OverItsLimit(List<long> askedAt) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            askedAt.Add(TimeProvider.System.GetTimestamp());

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("{}") });
        }
    }
}
