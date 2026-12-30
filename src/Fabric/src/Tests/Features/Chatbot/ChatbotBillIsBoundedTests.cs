using Bit.BlazorUI;
using Bit.Fabric.Server.Api.Features.Chatbot;
using Bit.Fabric.Server.Api.Infrastructure.SignalR;
using Bit.Fabric.Shared.Features.Chatbot;
using Microsoft.Extensions.AI;
using static Bit.Fabric.Tests.Features.Chatbot.TestAiChatPanel;
using static Bit.Fabric.Tests.Features.Chatbot.TestVoiceCall;

namespace Bit.Fabric.Tests.Features.Chatbot;

[TestClass]
public class ChatbotBillIsBoundedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Every question is paid for at the model's provider, so the server bounds the customer's bill whatever the panel
    /// sends: an over-long message is refused, an over-long conversation is trimmed to its newest messages - in a voice
    /// call too - and an over-long message in it dropped, answers are asked for no longer than the configured cap, and a
    /// burst of questions is refused past the per-minute limit with the time to wait, even from several addresses of one network.
    /// </summary>
    [TestMethod]
    public async Task ChatbotBillIsBounded()
    {
        var cancellationToken = TestContext.CancellationToken;
        var chatClient = new TestChatClient();
        var realtime = new TestRealtimeCallClient();

        await using var server = BuildServerWith(chatClient, services => ReplaceTheProvider(services, realtime));
        await server.Start(cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);

        // ---- An over-long message never reaches the model, and its answer ends, as failed, rather than leave the panel waiting ----
        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User))
        {
            var refused = await panel.Ask(new string('a', AiChatMessage.MaxContentLength + 1), cancellationToken: cancellationToken);

            Assert.IsEmpty(chatClient.ReceivedConversations, "A message longer than any the panel sends reached the model.");
            Assert.AreEqual(BitAiMessageStatus.Failed, refused.Status);
            Assert.IsNotNull(refused.Error, "The answer says why it failed.");
            Assert.AreEqual(string.Format(AppStrings.AiChatMessageTooLong, AiChatMessage.MaxContentLength), refused.Error.Message);
            Assert.IsFalse(refused.Error.IsRetryable, "Sending it again would be refused again, so the panel must not offer to.");

            await panel.Ask(new string('a', AiChatMessage.MaxContentLength), cancellationToken: cancellationToken);

            Assert.HasCount(1, chatClient.ReceivedConversations, "A message of exactly the longest length must still be answered.");
        }

        // ---- Every answer is asked for no longer than the configured cap ----
        var configuredCap = server.ApiApp.Services.GetRequiredService<IConfiguration>().GetValue<int?>("AI:ChatOptions:MaxOutputTokens");

        Assert.IsNotNull(configuredCap, "With no cap, an answer runs as long as the model allows.");
        Assert.IsNotNull(chatClient.LastStreamingOptions, "The model was never asked for an answer.");
        Assert.AreEqual(configuredCap, chatClient.LastStreamingOptions.MaxOutputTokens, "The configured cap didn't reach the model.");

        // ---- An over-long conversation is trimmed to its newest messages ----
        var longConversation = new BitAiConversation();

        for (var index = 0; index < AiChatProtocol.MaxHistory * 2; index++)
        {
            if (index % 2 == 0)
            {
                UserMessage(longConversation, $"message {index}");
            }
            else
            {
                SignedAnswer(longConversation, scope.ServiceProvider, $"message {index}");
            }
        }

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, longConversation))
        {
            await panel.Ask("the newest question", cancellationToken: cancellationToken);
        }

        var trimmed = chatClient.ReceivedConversations[^1];

        // The site's pages and the license, and the '### Variables:' system message, come on top of the history rather than out of it.
        Assert.HasCount(AiChatProtocol.MaxHistory + 2, trimmed, "The history grows the prompt, and the bill, with every question.");
        Assert.AreEqual("the newest question", trimmed[^1].Text, "Trimming drops the oldest turns, never the newest.");
        Assert.DoesNotContain(message => message.Text == "message 0", trimmed);

        // ---- An over-long message in the conversation is dropped, rather than reach the model or fail the answer ----
        var overLongAnswer = new string('a', AiChatMessage.MaxContentLength + 1);
        var overLongQuestion = new string('b', AiChatMessage.MaxContentLength + 1);

        var withOverLongMessages = new BitAiConversation();
        UserMessage(withOverLongMessages, "what is bit platform?");
        SignedAnswer(withOverLongMessages, scope.ServiceProvider, overLongAnswer);
        UserMessage(withOverLongMessages, overLongQuestion);

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, withOverLongMessages))
        {
            Assert.AreEqual(BitAiMessageStatus.Complete, (await panel.Ask("the newest question", cancellationToken: cancellationToken)).Status);
        }

        var dropped = chatClient.ReceivedConversations[^1];

        Assert.Contains(message => message.Text == "what is bit platform?", dropped, "The rest of the conversation still reaches the model.");
        Assert.DoesNotContain(message => message.Text == overLongAnswer || message.Text == overLongQuestion, dropped);

        // ---- A conversation of long messages is cut to the newest that fit, in a voice call too ----
        var longest = new string('a', AiChatMessage.MaxContentLength);
        var heavyConversation = new BitAiConversation();

        for (var index = 0; index < 10; index++)
        {
            UserMessage(heavyConversation, longest);
            SignedAnswer(heavyConversation, scope.ServiceProvider, longest);
        }

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, heavyConversation))
        {
            await panel.Ask("the newest question", cancellationToken: cancellationToken);
        }

        var cut = chatClient.ReceivedConversations[^1].Where(message => message.Role != ChatRole.System).ToArray();

        Assert.HasCount(6, cut, "The caller decides how much of the conversation is paid for.");
        Assert.AreEqual("the newest question", cut[^1].Text, "Cutting drops the oldest turns, never the newest.");

        var toldToTheCall = scope.ServiceProvider.GetRequiredService<AppChatbot>()
            .BelievableHistory([.. Enumerable.Repeat(new AiChatMessage { Role = AiChatMessageRole.User, Content = longest }, 20), new() { Role = AiChatMessageRole.User, Content = "the newest message" }]);

        Assert.HasCount(6, toldToTheCall);
        Assert.AreEqual("the newest message", toldToTheCall[^1].Content);

        // ---- A voice call's history is bounded like the text chat's ----
        await using (var client = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

            List<AiChatMessage> history = [.. Enumerable.Range(0, AiChatProtocol.MaxHistory + 5).Select(index => new AiChatMessage { Role = AiChatMessageRole.User, Content = $"message {index}" })];

            await Start(client, cancellationToken, history);

            var call = realtime.Calls.Single();

            Assert.AreSequenceEqual(history.TakeLast(AiChatProtocol.MaxHistory).Select(message => message.Content),
                                    call.Sideband.Sent().Select(sent => (string?)sent["item"]!["content"]![0]!["text"]));

            call.Sideband.End();
        }

        // ---- Past the per-minute limit questions are refused, and the panel is told when to ask again ----
        // Each question comes from another address of one IPv6 network, which is one caller.
        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User))
        {
            for (var question = 1; question <= ChatbotRateLimiter.MessagesPerMinute + 1; question++)
            {
                httpContext.Connection.RemoteIpAddress = IPAddress.Parse($"2001:db8::{question:x}");

                var conversationsBefore = chatClient.ReceivedConversations.Count;
                var answer = await panel.Ask($"question {question}", cancellationToken: cancellationToken);

                if (answer.Status is BitAiMessageStatus.Complete)
                {
                    Assert.HasCount(conversationsBefore + 1, chatClient.ReceivedConversations, "Every question within the limit reaches the model.");
                    continue;
                }

                Assert.HasCount(conversationsBefore, chatClient.ReceivedConversations, "The question past the limit reached the model.");
                Assert.IsNotNull(answer.Error, "The answer says why it failed.");
                Assert.AreEqual(BitAiErrorKind.RateLimit, answer.Error.Kind, "It's the limit, which the panel waits out.");
                Assert.IsTrue(answer.Error.IsRetryable, "Past the wait the same question is answered, so the panel offers it again.");
                Assert.IsNotNull(answer.Error.RetryAfter, "The panel is told how long to wait.");
                Assert.IsTrue(answer.Error.RetryAfter > TimeSpan.Zero && answer.Error.RetryAfter <= TimeSpan.FromMinutes(1), $"The wait is what's left of the minute, not {answer.Error.RetryAfter}.");
                return;
            }

            Assert.Fail($"{ChatbotRateLimiter.MessagesPerMinute + 1} questions in a row were all answered.");
        }
    }

    /// <summary>
    /// A model that keeps asking for tools reads the whole prompt again in every round, so one question has a few rounds, not
    /// the library's forty.
    /// </summary>
    [TestMethod]
    public async Task AQuestionHasAFewRoundsOfTools()
    {
        await using var server = new AppTestServer().Build(configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests");

        var rounds = server.ApiApp.Services.GetRequiredService<IChatClient>().GetService<FunctionInvokingChatClient>()?.MaximumIterationsPerRequest;

        Assert.IsNotNull(rounds);
        Assert.IsLessThan(40, rounds.Value, "One question reads the whole prompt as often as the library lets it.");
    }
}
