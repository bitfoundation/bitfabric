using Bit.BlazorUI;
using Bit.Fabric.Shared.Features.Chatbot;
using static Bit.Fabric.Tests.Features.Chatbot.TestAiChatPanel;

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
}
