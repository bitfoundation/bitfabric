using Bit.Fabric.Server.Api.Features.Chatbot;
using Bit.Fabric.Shared.Features.Chatbot;
using ZiggyCreatures.Caching.Fusion;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>DoNotParallelize: the prompt is every test server's.</summary>
[TestClass, DoNotParallelize]
public class ASavedPromptIsTheOneInUseTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task APromptSavedAsTheRequestEnds_Should_BeTheOneTheAssistantUses()
    {
        var cancellationToken = TestContext.CancellationToken;
        var abort = new AbortTheRequestOnceSaved(entity => entity is SystemPrompt);

        await using var server = new AppTestServer();
        await server.Build(configureTestApiAppServices: abort.AddTo).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        var chatbotController = client.GetController<IChatbotController>();
        var prompt = (await chatbotController.GetSystemPrompts(cancellationToken)).Single(prompt => prompt.PromptKind is PromptKind.Support);
        var (before, after) = (prompt.Markdown, $"{prompt.Markdown}\n<!-- {Guid.NewGuid()} -->");

        // The tests' Redis outlives a run, so it may hold the prompt of an older build.
        await server.ApiApp.Services.GetRequiredService<IFusionCache>().RemoveAsync(SystemPromptProvider.CacheKey(PromptKind.Support), token: cancellationToken);
        Assert.AreEqual(before, await UsedPrompt(), "The control: the prompt isn't cached.");

        try
        {
            prompt.Markdown = after;
            abort.IsOn = true;

            await Assert.ThrowsAsync<Exception>(() => chatbotController.UpdateSystemPrompt(prompt, cancellationToken));

            Assert.IsTrue(abort.Aborted, "The control: the request wasn't cut off after the save.");
            abort.IsOn = false;

            var used = before;

            for (var tries = 0; tries < 20 && used != after; tries++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
                used = await UsedPrompt();
            }

            await using var fresh = server.ApiApp.Services.CreateAsyncScope();
            Assert.AreEqual(after, await fresh.ServiceProvider.GetRequiredService<AppDbContext>().SystemPrompts.Where(p => p.PromptKind == PromptKind.Support).Select(p => p.Markdown).SingleAsync(cancellationToken), "The control: the prompt wasn't stored.");
            Assert.AreEqual(after[^80..], used[^80..], "10 seconds after the save the assistant still uses the old prompt.");
        }
        finally
        {
            await using var restore = server.ApiApp.Services.CreateAsyncScope();
            await restore.ServiceProvider.GetRequiredService<AppDbContext>().SystemPrompts.Where(p => p.PromptKind == PromptKind.Support).ExecuteUpdateAsync(set => set.SetProperty(p => p.Markdown, before), CancellationToken.None);
            await restore.ServiceProvider.GetRequiredService<IFusionCache>().RemoveAsync(SystemPromptProvider.CacheKey(PromptKind.Support), token: CancellationToken.None);
        }

        async Task<string> UsedPrompt()
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            return SystemPromptProvider.GetSystemPrompt(PromptKind.Support, scope.ServiceProvider);
        }
    }
}
