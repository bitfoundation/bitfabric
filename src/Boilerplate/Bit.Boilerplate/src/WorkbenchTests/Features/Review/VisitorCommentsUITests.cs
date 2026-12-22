namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// A visitor who reaches a copy from elsewhere, like a published demo or a tunnel. Their comments stay in their tab, and nothing
/// reaches the review the machine keeps.
/// </summary>
[TestClass, TestCategory("UITest")]
public class VisitorCommentsUITests : ReviewPageTest
{
    private const string AgentName = "Claude Code";

    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.ExtraHTTPHeaders = new Dictionary<string, string> { ["X-Forwarded-For"] = "203.0.113.7" };

        return options;
    }

    private async Task ExpectNoWayToChangeTheThread(ILocator thread)
    {
        await Expect(Tools.GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.Reply, Exact = true })).ToHaveCountAsync(0);
        await Expect(thread.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Reply, Exact = true })).ToHaveCountAsync(0);
        await Expect(thread.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Resolve, Exact = true })).ToHaveCountAsync(0);
        await Expect(thread.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Reopen, Exact = true })).ToHaveCountAsync(0);
        await Expect(thread.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.DeleteComment })).ToHaveCountAsync(0);
    }

    [TestMethod, OnDesktops]
    public async Task AVisitorsComment_Should_StayInTheirTabAndSaySo(WorkbenchSurface surface)
    {
        await ClearComments("buildings");
        await OpenWorkbench("buildings");

        var editor = View().GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true });

        await Press(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsAdd, Exact = true }));
        await Expect(editor).ToBeVisibleAsync();

        var text = Unique("Seen only by this visitor");

        await PickSpot(editor);
        await Composer.FillAsync(text);
        await Press(ToolsButton(WorkbenchStrings.Send));

        await Expect(ThreadWith(text)).ToBeVisibleAsync();
        await Expect(ThreadWith(text).Locator(".message.auto-reply")).ToContainTextAsync(WorkbenchStrings.CommentStaysInTab);

        Assert.DoesNotContain(t => t.Messages.Any(m => m.Text == text), await Server.Agent.GetThreads(CancellationToken.None), "The visitor's comment reached the machine's review.");

        var reply = Unique("A second thought");

        await ReplyBox.FillAsync(reply);
        await Press(ThreadWith(text).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Reply, Exact = true }));

        await Expect(ThreadWith(text)).ToContainTextAsync(reply);

        await Button(WorkbenchStrings.ModeBrowse).ClickAsync();

        await Press(View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Cancel, Exact = true }));
        await Expect(editor).ToHaveCountAsync(0);

        await Press(ThreadWith(text).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ShowView }));

        await WaitForViews();
        await Expect(editor).ToBeVisibleAsync();

        // Another tab, as this one is after a reload, doesn't see it.
        await Page.ReloadAsync();
        await WaitForViews();
        await OpenReview();

        await Expect(AgentLine).ToBeVisibleAsync();
        await Expect(ThreadWith(text)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheMachinesComments_Should_ShowLiveWithNoWayToChangeThem()
    {
        await ClearComments("shifts");

        var text = Unique("Left by the owner");
        var answer = Unique("Answered by the agent");
        var unanswered = Unique("Left by the owner, not answered yet");
        var done = Unique("Finished before this copy was published");
        var id = await SeedComment("shifts", text);
        var unansweredId = await SeedComment("shifts", unanswered);
        var doneId = await SeedComment("shifts", done);

        await Server.Agent.SetTasks(AgentName, id, [new("Read it", true), new("Answer it", false)], CancellationToken.None);
        await Server.Agent.Reply(AgentName, id, answer, CancellationToken.None);
        await Server.Agent.SetStatus(AgentName, doneId, WorkbenchReviewStatus.Done, CancellationToken.None);

        await OpenWorkbench("shifts");
        await OpenReview();

        await Expect(Page.GetByText(WorkbenchStrings.AgentNotConnected)).ToBeVisibleAsync();
        await Expect(AgentLine).ToHaveTextAsync(WorkbenchStrings.AgentOffline);
        await Expect(ToolsButton(WorkbenchStrings.PageStatusApproved)).ToHaveCountAsync(0);
        await Expect(Tools.GetByRole(AriaRole.Switch, new() { Name = WorkbenchStrings.ReplyNotifications })).ToHaveCountAsync(0);

        await Expect(ThreadWith(unanswered)).ToBeVisibleAsync();
        await Expect(ThreadWith(unanswered).Locator(".message.auto-reply")).ToHaveCountAsync(0);

        var thread = ThreadWith(answer);

        await Press(thread.Locator("button.thread-head"));

        await Expect(thread).ToContainTextAsync(text);
        await Expect(thread.GetByRole(AriaRole.List, new() { Name = WorkbenchStrings.AgentTasks }).Locator("li.done")).ToHaveTextAsync(["Read it"]);
        await Expect(thread.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ShowView })).ToBeVisibleAsync();

        await ExpectNoWayToChangeTheThread(thread);

        var liveAnswer = Unique("Answered while they watch");

        await Server.Agent.Reply(AgentName, unansweredId, liveAnswer, CancellationToken.None);

        await Expect(Tools.Locator(".message.from-agent").Filter(new() { HasText = liveAnswer })).ToBeVisibleAsync();

        await Press(ListButton(WorkbenchStrings.DoneComments));
        await OpenThread(done);

        await Expect(ThreadWith(done).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ShowView })).ToBeVisibleAsync();

        await ExpectNoWayToChangeTheThread(ThreadWith(done));
    }
}
