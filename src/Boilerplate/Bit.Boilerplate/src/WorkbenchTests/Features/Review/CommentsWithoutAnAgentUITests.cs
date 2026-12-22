namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>A comment written while no agent is connected: it is written all the same, and the review says what becomes of it.</summary>
[TestClass, TestCategory("UITest")]
public class CommentsWithoutAnAgentUITests : ReviewPageTest
{
    private const string AgentName = "Claude Code";

    private ILocator ThemeHeading => View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First;

    private ILocator AutoReply(string text) => ThreadWith(text).Locator(".message.auto-reply");

    private async Task OpenThemeWithNoAgent()
    {
        await ClearComments("theme");
        await SetAgentLastSeen(AgentName, null, DateTimeOffset.UtcNow.AddHours(-1));
        await OpenWorkbench("theme");
    }

    [TestMethod]
    public async Task AComment_Should_SayItWaitsUntilAnAgentConnectsOrAnswers()
    {
        await OpenThemeWithNoAgent();

        var text = Unique("Make the heading bolder");
        var id = await LeaveAComment(ThemeHeading, text);

        await Expect(AutoReply(text)).ToContainTextAsync(WorkbenchStrings.CommentWaitsForAgent);

        var thread = (await Server.Agent.GetThreads(CancellationToken.None)).Single(t => t.Id == id);

        Assert.HasCount(1, thread.Messages);

        await Server.Agent.Wait(AgentName, long.MaxValue, TimeSpan.Zero, CancellationToken.None);

        await Expect(AutoReply(text)).ToHaveCountAsync(0);

        // Once answered, it isn't told to wait when the agent goes away.
        await Server.Agent.Reply(AgentName, id, Unique("It is"), CancellationToken.None);
        await SetAgentLastSeen(AgentName, null, DateTimeOffset.UtcNow.AddHours(-1));

        await Expect(AgentLine).ToHaveTextAsync(WorkbenchStrings.NoAgentListening);
        await Expect(ThreadWith(text).Locator(".message.from-agent")).ToBeVisibleAsync();
        await Expect(AutoReply(text)).ToHaveCountAsync(0);
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task TheAgentThatConnectsLater_Should_FindTheComment(WorkbenchSurface surface)
    {
        await OpenThemeWithNoAgent();

        var text = Unique("Left before the agent was running");
        var id = await LeaveAComment(ThemeHeading, text);

        var thread = (await Server.Agent.GetThreads(CancellationToken.None)).Single(t => t.Id == id);

        Assert.AreEqual(WorkbenchReviewStatus.Open, thread.Status);
        await Expect(AutoReply(text)).ToContainTextAsync(WorkbenchStrings.CommentWaitsForAgent);
    }
}
