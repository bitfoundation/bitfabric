using Bit.BlazorUI;
using Microsoft.Extensions.AI;
using Boilerplate.Shared.Features.Chatbot;
using static Boilerplate.Tests.Features.Chatbot.TestAiChatPanel;

#pragma warning disable OPENAI001 // The Responses api's client is still marked experimental.

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>An answer that stops before its end doesn't pass for a finished one.</summary>
[TestClass]
public class AnAnswerThatStopsShortSaysSoTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>The model stops at AI:ChatOptions:MaxOutputTokens, reported the way OpenAI's Responses api streams it.</summary>
    [TestMethod]
    public async Task AnAnswerCutOffAtItsLongestLength_Should_SaySo()
    {
        const string written = "First, open the settings page and";

        using var httpClient = new HttpClient(new IncompleteResponse(written));
        var chatClient = new OpenAI.Responses.ResponsesClient(credential: new("fake-key"), options: new() { Transport = new System.ClientModel.Primitives.HttpClientPipelineTransport(httpClient) })
            .AsIChatClient("test-model");

        var answer = await Ask(chatClient);

        Assert.AreEqual(BitAiMessageStatus.Complete, answer.Status);
        Assert.AreEqual($"{written}\n\n*{AppStrings.AiChatAnswerCutOff}*", answer.GetText());
        Assert.AreEqual(written, Extra(answer, AiChatProtocol.Answer), "Read aloud and the next question take only the model's own words.");
    }

    [TestMethod]
    public async Task AnAnswerWithNothingInIt_Should_BeOfferedAgain()
    {
        var answer = await Ask(new TestChatClient { StreamingChunks = _ => [""] });

        Assert.AreEqual(BitAiMessageStatus.Failed, answer.Status);
        Assert.IsNotNull(answer.Error);
        Assert.IsTrue(answer.Error.IsRetryable);
    }

    private async Task<BitAiMessage> Ask(IChatClient chatClient)
    {
        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton(chatClient)),
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);
        await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User);

        return await panel.Ask("How do I change my email?", cancellationToken: TestContext.CancellationToken);
    }

    private sealed class IncompleteResponse(string text) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            object Response(string status, object? incompleteDetails) => new { id = "resp_1", @object = "response", created_at = 1, status, model = "test-model", incomplete_details = incompleteDetails, output = Array.Empty<object>() };

            object[] events =
            [
                new { type = "response.created", sequence_number = 0, response = Response("in_progress", null) },
                new { type = "response.output_text.delta", sequence_number = 1, item_id = "msg_1", output_index = 0, content_index = 0, delta = text },
                new { type = "response.incomplete", sequence_number = 2, response = Response("incomplete", new { reason = "max_output_tokens" }) }
            ];

            return new(HttpStatusCode.OK)
            {
                Content = new StringContent(string.Concat(events.Select(evt => $"data: {JsonSerializer.Serialize(evt)}\n\n")), System.Text.Encoding.UTF8, "text/event-stream")
            };
        }
    }
}
