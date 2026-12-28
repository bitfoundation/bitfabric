namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>What was typed and not sent yet is kept by what it is for, and only the newest of it.</summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchDraftStoreTests
{
    private static WorkbenchDraftStore NewStore()
    {
        var store = new WorkbenchDraftStore();
        new BlexManager().Register(store);
        return store;
    }

    [TestMethod]
    public void ADraft_Should_StayWithItsFieldUntilItIsForgottenOrEmptied()
    {
        var store = NewStore();
        var comment = WorkbenchDraft.Comment("theme");
        var answer = WorkbenchDraft.Answer("task", "region");
        var pin = new WorkbenchDraftPin("pane", "?theme=dark", new("main", "BitButton", "Save", 0.5, 0.5));

        store.Pin(comment, pin);
        store.Write(comment, "Make it blue");
        store.Pick(answer, ["West Europe"]);
        store.Write(answer, "Closest to us");

        Assert.AreEqual("Make it blue", store.TextOf(comment));
        Assert.AreEqual(pin, store.Find(comment)!.Pin, "The spot stays with the text.");
        Assert.AreSequenceEqual(new[] { "West Europe" }, store.Find(answer)!.Picked);
        Assert.IsNull(store.TextOf(WorkbenchDraft.Comment("settings")), "Another page has its own.");

        store.Forget(comment);
        store.Write(answer, "");

        Assert.IsNull(store.Find(comment));
        Assert.AreSequenceEqual(new[] { "West Europe" }, store.Find(answer)!.Picked, "A pick stays without its words.");

        store.Pick(answer, []);

        Assert.IsEmpty(store.Drafts, "What is empty isn't kept.");
    }

    [TestMethod]
    public void OnlyTheNewestDrafts_Should_BeKept()
    {
        var store = NewStore();

        store.Write(WorkbenchDraft.Reply("first"), "The oldest");
        store.Write(WorkbenchDraft.Reply("second"), "The next");

        for (var i = 0; i < 48; i++)
        {
            store.Write(WorkbenchDraft.Reply($"other-{i}"), "Text");
        }

        // Written again, so it isn't the oldest any more.
        store.Write(WorkbenchDraft.Reply("first"), "Still being written");
        store.Write(WorkbenchDraft.Reply("last"), "One more");

        Assert.HasCount(50, store.Drafts);
        Assert.AreEqual("Still being written", store.TextOf(WorkbenchDraft.Reply("first")));
        Assert.IsNull(store.Find(WorkbenchDraft.Reply("second")));
    }
}
