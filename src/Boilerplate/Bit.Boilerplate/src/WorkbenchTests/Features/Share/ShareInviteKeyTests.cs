using Bunit;
using TestContext = Microsoft.VisualStudio.TestTools.UnitTesting.TestContext;

namespace Boilerplate.WorkbenchTests.Features.Share;

/// <summary>
/// Deleting the invite key's file revokes every invite, so a link copied after it carries the key that counts from then on, also
/// from a dialog that was open before. Not in parallel: the document holds one link at a time, and the key is one for all.
/// </summary>
[TestClass, TestCategory("UITest"), DoNotParallelize]
public class ShareInviteKeyTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ALinkCopiedAfterTheKeyWasReplaced_Should_CarryTheNewKey()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;

        if (await server.Agent.GetShare(TestContext.CancellationToken) is { } left)
        {
            await server.Agent.RemoveShare(left.Id, TestContext.CancellationToken);
        }

        await server.Agent.Wait("Codex", long.MaxValue, TimeSpan.Zero, TestContext.CancellationToken);

        await using var ctx = WorkbenchBunit.Create(server: server);
        // Everyone who gets a link to the Progress page is invited, so it always carries the key.
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("progress");

        var session = await ctx.OpenReview("Sarah");
        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(session.IsAgentConnected && session.ShareLink is null), ready => ready);

        Assert.IsTrue(await ctx.Renderer.Dispatcher.InvokeAsync(() => session.RequestShare("http://localhost:6030", ["*@example.com"], "Sarah")));

        var link = (await WorkbenchTestReviewer.WaitFor(() => server.Agent.GetShare(TestContext.CancellationToken), share => share is not null))!;

        try
        {
            Assert.IsTrue(await server.Agent.ClaimShare("Codex", link.Id, TestContext.CancellationToken));
            Assert.IsTrue(await server.Agent.CompleteShare("Codex", link.Id, "https://calm-river.trycloudflare.com", null, TestContext.CancellationToken));
            await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(session.ShareLink), share => share is { Status: WorkbenchShareStatus.Ready });

            var cut = ctx.Render<ShareDialog>();

            string Copy()
            {
                cut.FindAll("button").Single(b => b.TextContent.Trim() is var text && (text == WorkbenchStrings.ShareCopy || text == WorkbenchStrings.ShareCopied)).Click();

                return ctx.JSInterop.Invocations.Where(i => i.Identifier.EndsWith("writeText", StringComparison.OrdinalIgnoreCase)).SelectMany(i => i.Arguments).OfType<string>().Last();
            }

            var before = WorkbenchReviewers.Key;
            Assert.AreEqual($"https://calm-river.trycloudflare.com/progress?{WorkbenchReviewers.QueryName}={before}", Copy());

            File.Delete(Path.Combine(WorkbenchFolders.Reviews, "reviewer-key.txt"));

            var copied = Copy();

            Assert.AreNotEqual(before, WorkbenchReviewers.Key);
            Assert.AreEqual($"https://calm-river.trycloudflare.com/progress?{WorkbenchReviewers.QueryName}={WorkbenchReviewers.Key}", copied);
        }
        finally
        {
            await server.Agent.RemoveShare(link.Id, CancellationToken.None);
        }
    }
}
