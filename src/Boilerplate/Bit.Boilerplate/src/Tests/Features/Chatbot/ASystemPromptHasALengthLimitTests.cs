using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.Tests.Features.Identity;

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>Every question sends the whole prompt to the model, so one without an end would make each of them cost more.</summary>
[TestClass]
public class ASystemPromptHasALengthLimitTests
{
    [TestMethod]
    public async Task ATooLongPrompt_Should_BeRefused()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        var chatbot = client.GetController<IChatbotController>();
        var prompt = (await chatbot.GetSystemPrompts(cancellationToken)).First(prompt => prompt.PromptKind is PromptKind.Support);
        prompt.Markdown = new string('a', SystemPromptDto.MarkdownMaxLength + 1);

        var refusal = await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => chatbot.UpdateSystemPrompt(prompt, cancellationToken));

        Assert.AreEqual(nameof(SystemPromptDto.Markdown), refusal.Payload.Details.Single().Name);
    }

    public TestContext TestContext { get; set; } = default!;
}
