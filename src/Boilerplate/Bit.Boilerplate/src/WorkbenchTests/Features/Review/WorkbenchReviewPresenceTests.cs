namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>The agents that are online, and the comment one of them works on while it also waits for the next.</summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchReviewPresenceTests
{
    private static readonly HashSet<string> themePage = ["theme"];

    [TestMethod]
    [DataRow(null, true)]
    [DataRow("home,theme", true)]
    [DataRow("home", false, DisplayName = "Another chat of the same agent, which hears other pages")]
    public void ALongPieceOfWork_Should_StayWithItsCommentWhileTheAgentKeepsWaiting(string? pages, bool isRenewed)
    {
        var presence = new WorkbenchReviewPresence();
        var taken = DateTimeOffset.UtcNow - WorkbenchReviewAgentInfo.OnlineFor + TimeSpan.FromSeconds(30);

        presence.Record(new("Claude Code", themePage, "comment", taken));
        presence.Listens("Claude Code", pages?.Split(',').ToHashSet());

        Assert.AreEqual(isRenewed, presence.Agents.Single(agent => agent.ThreadId == "comment").At > taken);
    }

    [TestMethod]
    public void AFinishedComment_Should_NotComeBackWithTheNextWait()
    {
        var presence = new WorkbenchReviewPresence();

        presence.Record(new("Claude Code", themePage, "comment", DateTimeOffset.UtcNow));
        presence.Record(new("Claude Code", themePage, null, DateTimeOffset.UtcNow));
        presence.Listens("Claude Code", null);

        Assert.IsTrue(presence.Agents.All(agent => agent.ThreadId is null));
    }
}
