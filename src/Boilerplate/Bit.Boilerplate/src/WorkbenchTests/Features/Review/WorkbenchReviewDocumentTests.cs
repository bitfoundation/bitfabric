using Bit.Bcrdt;

namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// The review document is shared by every browser and the agent, and kept on disk, so what it reads back and what it
/// trims decide what each of them sees.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchReviewDocumentTests
{
    private static readonly WorkbenchReviewAnchor anchor = new("div.card > button", "BitButton", "Save", 0.25, 0.75);

    private readonly BcrdtDocument document = new();

    private BcrdtMap Threads => document.GetMap("threads");

    private void Edit(Action edit) => document.Transact(_ => edit());

    private WorkbenchReviewThread Thread(string id) => WorkbenchReviewDocument.ReadThreads(Threads).Single(t => t.Id == id);

    [TestMethod]
    public void Threads_Should_BeNumberedInTheOrderTheyWereMade()
    {
        Edit(() =>
        {
            WorkbenchReviewDocument.AddThread(Threads, "a", "theme", "", anchor, "R", "first", false);
            WorkbenchReviewDocument.AddThread(Threads, "c", "theme", "", anchor, "R", "third", false);
        });

        Assert.IsGreaterThan(Thread("a").Number, Thread("c").Number);
    }

    [TestMethod]
    public void AReviewersReply_Should_ReopenAThreadAndRaiseItsSequence()
    {
        Edit(() => WorkbenchReviewDocument.AddThread(Threads, "a", "theme", "", anchor, "R", "first", false));
        Edit(() => WorkbenchReviewDocument.SetStatus(Threads, "a", WorkbenchReviewStatus.Done, fromAgent: true));

        var before = Thread("a").Sequence;

        Assert.IsTrue(WorkbenchReviewDocument.AddMessage(Threads, "a", fromAgent: false, "R", "Not quite"));

        var thread = Thread("a");

        Assert.AreEqual(WorkbenchReviewStatus.Open, thread.Status);
        Assert.IsGreaterThan(before, thread.Sequence);
        Assert.HasCount(2, thread.Messages);
    }

    [TestMethod]
    public void TheAgentsReply_Should_NeitherReopenNorWakeTheAgentItself()
    {
        Edit(() => WorkbenchReviewDocument.AddThread(Threads, "a", "theme", "", anchor, "R", "first", false));
        Edit(() => WorkbenchReviewDocument.SetStatus(Threads, "a", WorkbenchReviewStatus.Done, fromAgent: true));

        var before = Thread("a").Sequence;

        Edit(() => WorkbenchReviewDocument.AddMessage(Threads, "a", fromAgent: true, "Claude", "Done, it's bigger now"));

        var thread = Thread("a");

        Assert.AreEqual(WorkbenchReviewStatus.Done, thread.Status);
        Assert.AreEqual(before, thread.Sequence);
        Assert.IsTrue(thread.Messages[^1].FromAgent);
    }

    [TestMethod]
    public void AReviewerReopeningAThread_Should_RaiseItsSequence()
    {
        Edit(() => WorkbenchReviewDocument.AddThread(Threads, "a", "theme", "", anchor, "R", "first", false));

        var created = Thread("a").Sequence;

        Edit(() => WorkbenchReviewDocument.SetStatus(Threads, "a", WorkbenchReviewStatus.Working, fromAgent: true));
        Assert.AreEqual(created, Thread("a").Sequence, "The agent's own status changes don't wake it.");

        Edit(() => WorkbenchReviewDocument.SetStatus(Threads, "a", WorkbenchReviewStatus.Open, fromAgent: false));
        Assert.IsGreaterThan(created, Thread("a").Sequence);
    }

    [TestMethod]
    public void NextSequence_Should_OnlyGrowEvenWhenCalledAtOnce()
    {
        var values = new ConcurrentBag<long>();

        Parallel.For(0, 2_000, _ => values.Add(WorkbenchReviewDocument.NextSequence()));

        Assert.HasCount(2_000, values.Distinct());
    }

    [TestMethod]
    public void AnUnreadableEntry_Should_LeaveTheOthersReadable()
    {
        Edit(() =>
        {
            WorkbenchReviewDocument.AddThread(Threads, "a", "theme", "", anchor, "R", "Still here", false);
            Threads.Set("not-a-map", "text");
            Threads.Set("bad", new BcrdtMap());
        });

        Assert.AreEqual("Still here", Thread("a").Messages[0].Text);
    }
}
