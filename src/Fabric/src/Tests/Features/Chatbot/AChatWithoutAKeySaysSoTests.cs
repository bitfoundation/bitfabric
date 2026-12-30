using Bit.BlazorUI;
using Bit.Fabric.Server.Api.Features.Chatbot;
using Bit.Fabric.Shared.Features.Chatbot;
using static Bit.Fabric.Tests.Features.Chatbot.TestAiChatPanel;
using static Bit.Fabric.Tests.Features.Chatbot.TestVoiceCall;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>A checkout starts without an AI key: the chat answers that it isn't set up yet, in the user's language.</summary>
[TestClass]
public class AChatWithoutAKeySaysSoTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("fa-IR")]
    public async Task AQuestion_Should_BeAnsweredWithWhyTheChatCannotAnswer(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["AI:OpenAI:ChatApiKey"] = null;
            configuration["AI:Anthropic:ChatApiKey"] = null;
        }).Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);
        await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, extra: new Dictionary<string, object?> { [AiChatProtocol.CultureId] = culture.LCID });

        var answer = await panel.Ask("How do I change my email?", cancellationToken: TestContext.CancellationToken);

        Assert.AreEqual(BitAiMessageStatus.Complete, answer.Status);
        Assert.AreEqual(AppStrings.ResourceManager.GetString(nameof(AppStrings.AiChatNoModelAnswer), culture), answer.GetText());
    }

    /// <summary>Dictation, read aloud and voice calls each have a key of their own, and their buttons show without it.</summary>
    [TestMethod]
    public async Task TheVoiceFeatures_Should_SayTheyAreNotSetUp()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["AI:OpenAI:SpeechToTextApiKey"] = null;
            configuration["AI:OpenAI:TextToSpeechApiKey"] = null;
            configuration["AI:OpenAI:RealtimeApiKey"] = null;
        }).Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);

        const string answer = "It's in the settings.";
        var signature = server.ApiApp.Services.GetRequiredService<ChatbotAnswerSigner>().Sign(answer);

        Func<Task>[] uses =
        [
            () => client.HttpClient.PostAsync("api/v1/Chatbot/TranscribeSpeech", new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "recording" } }, TestContext.CancellationToken),
            () => client.HttpClient.PostAsJsonAsync("api/v1/Chatbot/SynthesizeSpeech", new { Text = answer, Signature = signature }, TestContext.CancellationToken),
            () => Start(client, TestContext.CancellationToken)
        ];

        foreach (var use in uses)
        {
            var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(use);

            Assert.AreEqual(AppStrings.AiChatVoiceNotSetUp, refused.Message);
        }
    }
}
