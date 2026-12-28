namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>Whoever opens the Workbench can upload pictures on its sample pages, so what is kept in memory is bounded.</summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchUploadsTests
{
    [TestMethod]
    public void OneMoreThanFits_Should_PushOutTheOldest()
    {
        var uploads = new WorkbenchUploads<int>();
        Guid[] ids = [.. Enumerable.Range(0, WorkbenchUploads<int>.MaxKept).Select(_ => Guid.NewGuid())];

        for (var i = 0; i < ids.Length; i++)
        {
            uploads.Keep(ids[i], i);
        }

        // Replaced, so it is the newest now.
        uploads.Keep(ids[0], 100);
        uploads.Keep(Guid.NewGuid(), 101);

        Assert.HasCount(WorkbenchUploads<int>.MaxKept, uploads.All);
        Assert.IsTrue(uploads.TryFind(ids[0], out var replaced));
        Assert.AreEqual(100, replaced);
        Assert.IsFalse(uploads.TryFind(ids[1], out _));
        Assert.IsTrue(uploads.TryFind(ids[2], out _));
    }
}
