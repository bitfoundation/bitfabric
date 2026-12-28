using Boilerplate.LandingPage.Server;
using Boilerplate.LandingPage.Server.Features.Chat;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Boilerplate.LandingPage.Tests.Features;

[TestClass]
public class ChatModelTests
{
    private static readonly RecordingChatClient model = new();
    private static LandingTestServer server = default!;

    [ClassInitialize]
    public static async Task Start(TestContext testContext)
    {
        server = await new LandingTestServer().Start(after: services => services.AddSingleton<IChatClient>(model));
    }

    [ClassCleanup]
    public static async Task Stop()
    {
        await server.DisposeAsync();
    }

    [TestMethod]
    public async Task TheModel_Should_GetTheChatOptionsOfTheSettingsOnly()
    {
        await using var scope = server.Services.CreateAsyncScope();
        var chat = scope.ServiceProvider.GetRequiredService<LandingChatService>();

        var conversation = new BitAiConversation();
        conversation.AddMessage(BitAiRole.User, "What does it cost?");

        var answer = "";
        await foreach (var evt in chat.StreamAsync(new(conversation.Messages)
        {
            Context = new Dictionary<string, object?> { [LandingChatContext.Site] = LandingSites.All[0].Key, [LandingChatContext.Culture] = "en-US" }
        }, CancellationToken.None))
        {
            answer += (evt as BitAiTextDeltaEvent)?.Delta;
        }

        var configured = server.Services.GetRequiredService<LandingServerSettings>().AI.ChatOptions;

        Assert.AreEqual("It costs nothing.", answer);
        Assert.IsNotNull(model.Options);
        Assert.AreEqual(configured.Temperature, model.Options.Temperature);
        Assert.AreEqual(configured.MaxOutputTokens, model.Options.MaxOutputTokens);

        var configuredReasoning = (configured.Reasoning?.Effort, configured.Reasoning?.Output);
        var givenReasoning = (model.Options.Reasoning?.Effort, model.Options.Reasoning?.Output);
        Assert.AreEqual(configuredReasoning, givenReasoning);
    }

    [TestMethod]
    public async Task ALongConversation_Should_BeAnsweredFromItsNewestTurns()
    {
        await using var scope = server.Services.CreateAsyncScope();
        var chat = scope.ServiceProvider.GetRequiredService<LandingChatService>();

        // The browser keeps the conversation and a visitor may carry on far past what one question sends the model
        var conversation = new BitAiConversation();
        foreach (var exchange in Enumerable.Range(1, 15))
        {
            conversation.AddMessage(BitAiRole.User, $"Question {exchange}?");
            conversation.AddMessage(BitAiRole.Assistant, $"Answer {exchange}.");
        }
        conversation.AddMessage(BitAiRole.User, "And the last one?");

        var answer = "";
        await foreach (var evt in chat.StreamAsync(Question(conversation), CancellationToken.None))
        {
            answer += (evt as BitAiTextDeltaEvent)?.Delta;
        }

        Assert.AreEqual("It costs nothing.", answer);

        var turns = model.Messages.Where(message => message.Role != ChatRole.System).ToArray();
        Assert.HasCount(LandingChatContext.MaxTurns, turns);
        Assert.AreEqual("And the last one?", turns[^1].Text);
    }

    /// <summary>The browser sends the conversation, so what it says the model answered is a visitor's text too.</summary>
    [TestMethod]
    public async Task AnEarlierAnswerOfAnyLength_Should_SendTheModelABoundedConversation()
    {
        await using var scope = server.Services.CreateAsyncScope();
        var chat = scope.ServiceProvider.GetRequiredService<LandingChatService>();

        var conversation = new BitAiConversation();
        conversation.AddMessage(BitAiRole.User, "What does it cost?");
        conversation.AddMessage(BitAiRole.Assistant, new string('a', 50_000));
        conversation.AddMessage(BitAiRole.User, "And later?");

        await foreach (var evt in chat.StreamAsync(Question(conversation), CancellationToken.None))
        {
            Assert.IsNotInstanceOfType<BitAiErrorEvent>(evt);
        }

        var turns = model.Messages.Where(message => message.Role != ChatRole.System).ToArray();
        Assert.HasCount(3, turns);
        Assert.HasCount(LandingChatService.MaxAnswerLength, turns[1].Text);
        Assert.AreEqual("And later?", turns[2].Text);
    }

    [TestMethod]
    public async Task AProviderThatTakesTooLong_Should_BeAFailureTheVisitorSees_AndInTheLog()
    {
        var log = new RecordingErrorLog();
        await using var slow = await new LandingTestServer().Start(builder => builder.Logging.AddProvider(log), services => services.AddSingleton<IChatClient>(new RecordingChatClient { Failure = new TaskCanceledException("The provider took too long.") }));
        await using var scope = slow.Services.CreateAsyncScope();

        var conversation = new BitAiConversation();
        conversation.AddMessage(BitAiRole.User, "What does it cost?");

        List<BitAiEvent> events = [];
        await foreach (var evt in scope.ServiceProvider.GetRequiredService<LandingChatService>().StreamAsync(Question(conversation), CancellationToken.None))
        {
            events.Add(evt);
        }

        Assert.IsTrue(events.OfType<BitAiErrorEvent>().Single().Error.IsRetryable);
        Assert.Contains("The provider took too long.", log.Errors);
    }

    [TestMethod]
    public void EverySample_Should_HaveFactsForItsChat()
    {
        foreach (var site in LandingSites.All)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(LandingChatPrompts.Get(site, LandingCultures.Default)), site.Key);
        }
    }

    [TestMethod]
    public async Task UnderBlazorServer_Questions_Should_CountAgainstTheSameAllowance()
    {
        await using var scope = server.Services.CreateAsyncScope();
        var backend = scope.ServiceProvider.GetRequiredService<ILandingChatBackend>();

        var conversation = new BitAiConversation();
        conversation.AddMessage(BitAiRole.User, "What does it cost?");
        var request = BitAiWireSerializer.SerializeRequest(BitAiWireSerializer.ToSnapshot(Question(conversation)));

        async Task<List<BitAiEvent>> Ask()
        {
            List<BitAiEvent> events = [];

            await foreach (var item in backend.StreamAsync(request, CancellationToken.None))
            {
                events.Add(BitAiWireSerializer.Deserialize(item)!);
            }

            return events;
        }

        // The socket's allowance (See LandingChatEndpoints.AddLandingChat)
        foreach (var _ in Enumerable.Range(1, 30))
        {
            Assert.IsInstanceOfType<BitAiMessageCompletedEvent>((await Ask())[^1]);
        }

        var refused = (BitAiErrorEvent)(await Ask()).Single();
        Assert.IsFalse(refused.Error.IsRetryable);
        Assert.IsFalse(string.IsNullOrWhiteSpace(refused.Error.Message));
    }

    private static BitAiRequest Question(BitAiConversation conversation) => new(conversation.Messages)
    {
        Context = new Dictionary<string, object?> { [LandingChatContext.Site] = LandingSites.All[0].Key, [LandingChatContext.Culture] = "en-US" }
    };
}
