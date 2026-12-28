using Bit.Bcrdt;

namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// Every browser loads the review document and the agent reads it, so each text of a comment is kept to a fixed length, where it
/// is pinned included.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchReviewLengthsTests
{
    private readonly BcrdtDocument document = new();

    private BcrdtMap Threads => document.GetMap("threads");

    private WorkbenchReviewThread Add(string query, WorkbenchReviewAnchor anchor)
    {
        document.Transact(_ => WorkbenchReviewDocument.AddThread(Threads, "a", "theme", query, anchor, "R", "Here", false));

        return WorkbenchReviewDocument.ReadThreads(Threads).Single();
    }

    [TestMethod]
    public void WhereACommentIsPinned_Should_BeKeptToAFixedLength()
    {
        var endless = new string('a', 100_000);
        var thread = Add($"?theme=dark&variant={endless}", new(endless, endless, endless, 0.5, 0.5));

        Assert.IsLessThanOrEqualTo(WorkbenchReviewDocument.MaxTextLength, thread.Anchor.Selector.Length);
        Assert.IsLessThanOrEqualTo(WorkbenchReviewDocument.MaxTextLength, thread.Anchor.Component!.Length);
        Assert.IsLessThanOrEqualTo(WorkbenchReviewDocument.MaxTextLength, thread.Anchor.Text!.Length);
        Assert.IsLessThanOrEqualTo(WorkbenchReviewDocument.MaxTextLength, thread.Query.Length);
    }

    [TestMethod]
    public void AnElementDeepInAPage_Should_KeepItsWholeSelector()
    {
        var selector = $"body{string.Concat(Enumerable.Repeat(" > div:nth-of-type(12)", 60))}";
        var thread = Add("?theme=dark&device=iphone", new(selector, "BitButton", "Save", 0.5, 0.5));

        Assert.AreEqual((selector, "BitButton", "Save", "?theme=dark&device=iphone"), (thread.Anchor.Selector, thread.Anchor.Component, thread.Anchor.Text, thread.Query));
    }
}
