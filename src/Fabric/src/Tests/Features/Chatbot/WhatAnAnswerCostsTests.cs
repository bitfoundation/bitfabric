using Anthropic.Models.Messages;
using Bit.Fabric.Server.Api.Infrastructure.Services;
using Bit.Fabric.Tests.Features.Growth;
using Bit.Fabric.Tests.Features.Identity;
using Microsoft.Extensions.AI;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>What the model is paid for an answer: most of it is read from the provider's cache, and each figure names who is paid.</summary>
[TestClass]
public class WhatAnAnswerCostsTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Anthropic's cache is found again only by a request that starts the same: its tools, then its first system message, which
    /// is what the api is told to keep for an hour.
    /// </summary>
    [TestMethod]
    public async Task AVisitorsQuestionAndASignedInUsers_Should_StartTheSame()
    {
        var chatClient = new TestChatClient();
        await using var server = await StartServer(chatClient);

        await Ask(server, new ClaimsPrincipal(new ClaimsIdentity()));
        var (visitorsTools, visitorsStart) = (ToolsOf(chatClient), chatClient.ReceivedConversations[^1][0]);

        await Ask(server, new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new(ClaimTypes.Name, "Jane")], "Test")));
        var (usersTools, usersStart) = (ToolsOf(chatClient), chatClient.ReceivedConversations[^1][0]);

        Assert.AreEqual(visitorsTools, usersTools);
        Assert.AreEqual(ChatRole.System, usersStart.Role);
        Assert.AreEqual(visitorsStart.Text, usersStart.Text);

        foreach (var start in new[] { visitorsStart, usersStart })
        {
            var kept = start.Contents[^1].AdditionalProperties?.Values.OfType<CacheControlEphemeral>().SingleOrDefault();
            Assert.IsNotNull(kept, "Nothing tells the api to keep the site and the license.");
            var time = kept.Ttl?.Value();
            Assert.AreEqual(Ttl.Ttl1h, time);
        }
    }

    [TestMethod, DoNotParallelize]
    public async Task AnAnswersUsage_Should_NameWhoWroteIt()
    {
        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, _) => [new(ChatRole.Assistant, "Hi"), new(ChatRole.Assistant, [new UsageContent(new() { InputTokenCount = 100, CachedInputTokenCount = 90, OutputTokenCount = 5 })])]
        };
        await using var server = await StartServer(chatClient);
        using var recorder = new MetricRecorder("gen_ai.client.token.usage");

        await Ask(server, new ClaimsPrincipal(new ClaimsIdentity()));

        Assert.AreEqual(1, recorder.Count("gen_ai.client.token.usage", ("gen_ai.token.type", "input_cached"), ("gen_ai.provider.name", "anthropic")), string.Join(", ", recorder.AllTags));
    }

    private async Task<AppTestServer> StartServer(TestChatClient chatClient)
    {
        var server = new AppTestServer();

        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(new AnthropicPromptCache(chatClient, "claude-test"))),
            configureTestConfiguration: configuration => configuration["AI:Anthropic:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(TestContext.CancellationToken);

        return server;
    }

    private async Task Ask(AppTestServer server, ClaimsPrincipal user)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        TestAiChatPanel.SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);
        await using var panel = new TestAiChatPanel(scope.ServiceProvider, user);

        await panel.Ask("Does it work offline?", cancellationToken: TestContext.CancellationToken);
    }

    private static string ToolsOf(TestChatClient chatClient)
        => string.Join("\n", chatClient.LastStreamingOptions!.Tools!.Cast<AIFunction>().Select(tool => $"{tool.Name} {tool.Description} {tool.JsonSchema}"));
}
