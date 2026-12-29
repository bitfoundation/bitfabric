using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>
/// The Review tab, rendered in memory against a real review session. Each test reviews a page key of its own, so the
/// comments it lists are only its own.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class ReviewPanelTests
{
    private static readonly WorkbenchReviewAnchor anchor = new("main .card button", "BitButton", "Save", 0.5, 0.5);

    private readonly WorkbenchPageInfo page = WorkbenchPageCatalog.Find("theme")! with { Key = $"bunit-{Guid.NewGuid():N}" };

    private static async Task<WorkbenchReviewSession> OpenSession(BunitContext ctx)
    {
        var session = ctx.Services.GetRequiredService<WorkbenchReviewSession>();

        await session.Open("Sarah");

        return session;
    }

    /// <summary>Waits for a message over the page. One nobody listened for yet is kept for the first who does, and a listener is held weakly, so it is kept here until then.</summary>
    private static async Task ExpectMessage(BunitContext ctx, string message)
    {
        var shown = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<object?, Task> listener = payload =>
        {
            shown.TrySetResult((((string Title, string Body, BitColor Color))payload!).Title);
            return Task.CompletedTask;
        };

        ctx.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.SHOW_SNACK, listener);

        Assert.AreEqual(message, await shown.Task.WaitAsync(TimeSpan.FromSeconds(15)));
        GC.KeepAlive(listener);
    }

    private IRenderedComponent<ReviewPanel> Render(BunitContext ctx, Action<ComponentParameterCollectionBuilder<ReviewPanel>>? parameters = null)
    {
        return ctx.Render<ReviewPanel>(p =>
        {
            p.Add(x => x.Page, page).Add(x => x.ReviewerName, "Sarah");
            parameters?.Invoke(p);
        });
    }

    [TestMethod]
    public async Task CtrlOrCmdEnter_Should_SendTheCommentAndPlainEnterShouldNot()
    {
        await using var ctx = WorkbenchBunit.Create();
        await OpenSession(ctx);

        List<string> sent = [];
        var cut = Render(ctx, p => p.Add(x => x.PendingAnchor, anchor).Add(x => x.OnSend, Save));

        // As the page does: the draft goes once the comment is saved.
        Task<bool> Save(string text)
        {
            sent.Add(text);
            ctx.Services.GetRequiredService<WorkbenchDraftStore>().Forget(WorkbenchDraft.Comment(page.Key));

            return Task.FromResult(true);
        }

        var composer = cut.Find($"textarea[aria-label='{WorkbenchStrings.NewComment}']");

        composer.Input("Make the button blue");
        composer.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.IsEmpty(sent, "Enter alone starts a new line.");

        composer.KeyDown(new KeyboardEventArgs { Key = "Enter", CtrlKey = true });

        cut.WaitForAssertion(() => Assert.AreSequenceEqual(new[] { "Make the button blue" }, sent));

        cut.Find($"textarea[aria-label='{WorkbenchStrings.NewComment}']").KeyDown(new KeyboardEventArgs { Key = "Enter", CtrlKey = true });

        Assert.HasCount(1, sent, "The draft is cleared once it is sent, so a second Ctrl+Enter sends nothing.");

        composer = cut.Find($"textarea[aria-label='{WorkbenchStrings.NewComment}']");
        composer.Input("Bigger");
        composer.KeyDown(new KeyboardEventArgs { Key = "Enter", MetaKey = true });

        cut.WaitForAssertion(() => Assert.AreSequenceEqual(new[] { "Make the button blue", "Bigger" }, sent));
    }

    [TestMethod]
    public async Task ACommentsTime_Should_BeTheViewersOwn()
    {
        await using var ctx = WorkbenchBunit.Create();

        // A zone no machine that runs the tests is in: a quarter of an hour off everyone else's.
        ctx.JSInterop.SetupModule(i => i.Identifier is "Intl.DateTimeFormat").Setup<JsonElement>("resolvedOptions").SetResult(JsonSerializer.SerializeToElement(new { timeZone = "Pacific/Chatham" }));

        var session = await OpenSession(ctx);
        var id = (await session.AddThread(page.Key, "", anchor, "Sarah", "Align the icons", null))!;
        var at = session.Threads.Single(t => t.Id == id).Messages.Single().At;

        var time = Render(ctx, p => p.Add(x => x.SelectedThreadId, id)).Find(".message-time").TextContent;

        Assert.AreEqual(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(at, "Pacific/Chatham").ToString("g", CultureInfo.CurrentUICulture), time);
    }

    [TestMethod]
    public async Task TheSendButton_Should_WaitForText()
    {
        await using var ctx = WorkbenchBunit.Create();
        await OpenSession(ctx);

        string? sent = null;
        var cut = Render(ctx, p => p.Add(x => x.PendingAnchor, anchor).Add(x => x.OnSend, text => Task.FromResult((sent = text) is not null)));

        var send = () => cut.FindAll("button").Single(b => b.TextContent.Trim() == WorkbenchStrings.Send);

        Assert.AreEqual("true", send().GetAttribute("aria-disabled"));

        cut.Find($"textarea[aria-label='{WorkbenchStrings.NewComment}']").Input("   ");
        Assert.AreEqual("true", send().GetAttribute("aria-disabled"), "Blank text isn't a comment.");

        cut.Find($"textarea[aria-label='{WorkbenchStrings.NewComment}']").Input("Fine");
        send().Click();

        cut.WaitForAssertion(() => Assert.AreEqual("Fine", sent));
    }

    [TestMethod]
    public async Task ACommentThatCouldNotBeSaved_Should_StayInTheFieldAndSaySo()
    {
        await using var ctx = WorkbenchBunit.Create();
        await OpenSession(ctx);

        var cut = Render(ctx, p => p.Add(x => x.PendingAnchor, anchor).Add(x => x.OnSend, _ => Task.FromResult(false)));

        cut.Find($"textarea[aria-label='{WorkbenchStrings.NewComment}']").Input("Make it blue");
        cut.FindAll("button").Single(b => b.TextContent.Trim() == WorkbenchStrings.Send).Click();

        await ExpectMessage(ctx, WorkbenchStrings.CommentNotSaved);
        Assert.AreEqual("Make it blue", cut.Find($"textarea[aria-label='{WorkbenchStrings.NewComment}']").GetAttribute("value"));
    }

    [TestMethod, DoNotParallelize]
    public async Task AReplyWrittenWhileTheInviteWasTakenBack_Should_BeKeptAndSaySo()
    {
        await using var ctx = WorkbenchBunit.Create(isLocal: false, isInvited: true);
        var session = await OpenSession(ctx);
        var id = (await session.AddThread(page.Key, "", anchor, "Sarah", "Align the icons", null))!;

        var cut = Render(ctx, p => p.Add(x => x.SelectedThreadId, id));

        cut.Find($"textarea[aria-label='{WorkbenchStrings.Reply}']").Input("And make them bigger");
        File.Delete(Path.Combine(WorkbenchFolders.Reviews, "reviewer-key.txt"));
        cut.FindAll("button").Single(b => b.TextContent.Trim() == WorkbenchStrings.Reply).Click();

        await ExpectMessage(ctx, WorkbenchStrings.CommentNotSaved);
        Assert.HasCount(1, session.Threads.Single(t => t.Id == id).Messages);
        Assert.AreEqual("And make them bigger", ctx.Services.GetRequiredService<WorkbenchDraftStore>().TextOf(WorkbenchDraft.Reply(id)));
    }

    [TestMethod]
    public async Task AReplyBeingWritten_Should_StayWithItsComment()
    {
        await using var ctx = WorkbenchBunit.Create();
        var session = await OpenSession(ctx);
        var first = await session.AddThread(page.Key, "", anchor, "Sarah", "First", null);
        var second = await session.AddThread(page.Key, "", anchor, "Sarah", "Second", null);

        var cut = Render(ctx, p => p.Add(x => x.SelectedThreadId, first));
        var reply = () => cut.Find($"textarea[aria-label='{WorkbenchStrings.Reply}']");

        reply().Input("For the first");
        cut.Render(p => p.Add(x => x.SelectedThreadId, second));

        Assert.IsTrue(string.IsNullOrEmpty(reply().GetAttribute("value")), "The other comment's field is empty.");

        cut.Render(p => p.Add(x => x.SelectedThreadId, first));

        Assert.AreEqual("For the first", reply().GetAttribute("value"));
    }

    [TestMethod]
    public async Task AReviewThatCouldNotBeOpened_Should_SaySoInsteadOfListingNoComments()
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = Render(ctx, p => p.Add(x => x.IsOpenFailed, true));

        Assert.Contains(WorkbenchStrings.LoadFailed, cut.Find("[role=alert]").TextContent);
        Assert.IsEmpty(cut.FindAll(".empty"));
    }

    [TestMethod]
    public async Task CtrlEnter_Should_SendAReplyOnTheSelectedComment()
    {
        await using var ctx = WorkbenchBunit.Create();
        var session = await OpenSession(ctx);
        var id = await session.AddThread(page.Key, "", anchor, "Sarah", "First thought", null);

        var cut = Render(ctx, p => p.Add(x => x.SelectedThreadId, id));

        var reply = cut.Find($"textarea[aria-label='{WorkbenchStrings.Reply}']");

        reply.Input("Second thought");
        reply.KeyDown(new KeyboardEventArgs { Key = "Enter", CtrlKey = true });

        cut.WaitForAssertion(() => Assert.HasCount(2, session.Threads.Single(t => t.Id == id).Messages));
        cut.WaitForAssertion(() => Assert.Contains("Second thought", cut.Markup));
    }

    [TestMethod]
    public async Task Delete_Should_AskOnceMore()
    {
        await using var ctx = WorkbenchBunit.Create();
        var session = await OpenSession(ctx);
        var id = await session.AddThread(page.Key, "", anchor, "Sarah", "Remove me", null);

        var cut = Render(ctx, p => p.Add(x => x.SelectedThreadId, id));

        cut.Find($"button[aria-label='{WorkbenchStrings.DeleteComment}']").Click();

        Assert.HasCount(1, session.ThreadsOf(page.Key));
        Assert.IsEmpty(cut.FindAll($"button[aria-label='{WorkbenchStrings.DeleteComment}']"), "Its place is Cancel's now, so a double press deletes nothing.");

        Assert.IsNotNull(ButtonWith(WorkbenchStrings.DeleteCommentConfirm).Closest("[aria-live]"), "A screen reader is told of the question, as the pressed button is gone.");

        ButtonWith(WorkbenchStrings.Cancel).Click();
        cut.Find($"button[aria-label='{WorkbenchStrings.DeleteComment}']").Click();
        ButtonWith(WorkbenchStrings.DeleteCommentConfirm).Click();

        cut.WaitForAssertion(() => Assert.IsEmpty(session.ThreadsOf(page.Key)));

        AngleSharp.Dom.IElement ButtonWith(string text) => cut.FindAll("button").Single(b => b.TextContent.Trim() == text);
    }

    [TestMethod]
    public async Task Resolving_Should_MoveACommentUnderDoneAndReopeningShouldBringItBack()
    {
        await using var ctx = WorkbenchBunit.Create();
        var session = await OpenSession(ctx);
        var id = await session.AddThread(page.Key, "", anchor, "Sarah", "Fix the spacing", null);
        await session.AddThread(page.Key, "", anchor, "Sarah", "Another one", null);

        var cut = Render(ctx, p => p.Add(x => x.SelectedThreadId, id));

        Assert.Contains(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.OpenComments, 2), cut.Markup);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == WorkbenchStrings.Resolve).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.AreEqual(WorkbenchReviewStatus.Done, session.Threads.Single(t => t.Id == id).Status);
            Assert.Contains(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.OpenComments, 1), cut.Markup);
            Assert.Contains(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.DoneComments, 1), cut.Markup);
        });

        cut.Render(p => p.Add(x => x.SelectedThreadId, id));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == WorkbenchStrings.Reopen).Click();

        cut.WaitForAssertion(() => Assert.AreEqual(WorkbenchReviewStatus.Open, session.Threads.Single(t => t.Id == id).Status));
    }

    [TestMethod]
    public async Task ThePageStatus_Should_BeSetFromTheReviewTab()
    {
        await using var ctx = WorkbenchBunit.Create();
        var session = await OpenSession(ctx);

        var cut = Render(ctx);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == WorkbenchStrings.PageStatusApproved).Click();

        cut.WaitForAssertion(() =>
        {
            var review = session.PageOf(page.Key);

            Assert.IsNotNull(review);
            Assert.AreEqual(WorkbenchPageStatus.Approved, review.Status);
            Assert.AreEqual("Sarah", review.By);
            Assert.AreEqual("true", cut.FindAll("button").Single(b => b.TextContent.Trim() == WorkbenchStrings.PageStatusApproved).GetAttribute("aria-pressed"));
        });
    }

    [TestMethod]
    public async Task AVisitorsComment_Should_ShowEvenWithTheSharedReviewNotOpen()
    {
        await using var ctx = WorkbenchBunit.Create(isLocal: false);

        var session = ctx.Services.GetRequiredService<WorkbenchReviewSession>();
        var id = await session.AddThread(page.Key, "", anchor, "Sarah", "Only in my tab", null);

        Assert.IsFalse(session.IsOpen);
        Assert.Contains(thread => thread.Id == id, session.Threads);
    }

    [TestMethod]
    public async Task ARemoteViewer_Should_SeeTheReviewAndCommentOnAPickedSpotButChangeNothingElse()
    {
        await using var ctx = WorkbenchBunit.Create(isLocal: false);
        await OpenSession(ctx);

        var cut = Render(ctx);

        Assert.Contains(WorkbenchStrings.AgentOffline, cut.Markup);
        Assert.IsEmpty(cut.FindAll("textarea"), "No composer until a spot is picked, and no reply box.");
        Assert.IsEmpty(cut.FindAll("button").Where(b => b.TextContent.Trim() == WorkbenchStrings.PageStatusApproved), "The page status is shown, not set.");
        Assert.Contains(WorkbenchStrings.PageStatusDraft, cut.Markup);

        cut.Render(p => p.Add(x => x.PendingAnchor, anchor));

        Assert.IsNotEmpty(cut.FindAll("textarea"));
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task TheAgentsProgress_Should_ShowAsItHappens()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;

        await using var ctx = WorkbenchBunit.Create(server: server);
        var session = await OpenSession(ctx);
        var id = (await session.AddThread(page.Key, "", anchor, "Sarah", "Align the icons", null))!;

        await WorkbenchTestReviewer.WaitFor(() => server.Agent.GetThreads(CancellationToken.None), threads => threads.Any(t => t.Id == id));

        var cut = Render(ctx, p => p.Add(x => x.SelectedThreadId, id));

        await server.Agent.SetStatus("Claude Code", id, WorkbenchReviewStatus.Working, CancellationToken.None);
        await server.Agent.SetTasks("Claude Code", id, [new("Find the icons", true), new("Align them", false)], CancellationToken.None);

        cut.WaitForAssertion(() =>
        {
            Assert.Contains(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.AgentWorkingOn, "Claude Code", 1), cut.Markup);
            Assert.Contains(WorkbenchStrings.ReviewStatusWorking, cut.Markup);
            Assert.Contains("Find the icons", cut.Markup);
        }, TimeSpan.FromSeconds(15));

        await server.Agent.Reply("Claude Code", id, "Aligned them on the baseline.", CancellationToken.None);

        cut.WaitForAssertion(() => Assert.Contains("Aligned them on the baseline.", cut.Markup), TimeSpan.FromSeconds(15));
    }
}
