using Bit.Bsync;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

namespace Boilerplate.Tests.Features.Todo;

/// <summary>What is left of an item two devices changed while one of them was offline: nothing either of them did is lost silently.</summary>
[TestClass]
public class OfflineTodoConflictsTests
{
    [TestMethod, TestCategory("FastTest")]
    public void TwoTitles_Should_WaitForTheUser()
    {
        Assert.AreEqual(BsyncConflictOutcome.Defer, Resolve(mine: item => item.Title = "Buy oat milk", server: item => item.Title = "Buy bread").Outcome);

        Assert.AreEqual(BsyncConflictOutcome.Defer, Resolve(mine: item => (item.Title, item.IsDone) = ("Buy oat milk", true), server: item => item.Title = "Buy bread").Outcome);
    }

    [TestMethod, TestCategory("FastTest")]
    public void ChangesToDifferentParts_Should_AllStay()
    {
        var resolution = Resolve(
            mine: item => (item.Title, item.Photos) = ("Buy oat milk", [.. item.Photos, Photo("mine")]),
            server: item => (item.IsDone, item.Photos) = (true, [.. item.Photos.Where(photo => photo.Id is not "removed"), Photo("theirs")]));

        Assert.AreEqual(BsyncConflictOutcome.UseResolved, resolution.Outcome);
        Assert.IsTrue(resolution.Resolved!.IsDone);
        Assert.AreEqual("Buy oat milk", resolution.Resolved.Title);
        Assert.AreSequenceEqual(new[] { "kept", "mine", "theirs" }, resolution.Resolved.Photos.Select(photo => photo.Id), SequenceOrder.InAnyOrder);
    }

    [TestMethod, TestCategory("FastTest")]
    public void TheSameChange_Should_AskNothing()
    {
        Assert.AreEqual(BsyncConflictOutcome.UseMaster, Resolve(mine: item => item.Title = "Buy bread", server: item => item.Title = "Buy bread").Outcome);
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow(true, BsyncConflictOutcome.KeepFork)]
    [DataRow(false, BsyncConflictOutcome.UseMaster)]
    public void DeletedOnOneAndChangedOnTheOther_Should_KeepTheLater(bool mineIsLater, BsyncConflictOutcome expected)
    {
        Assert.AreEqual(expected, Resolve(mine: item => item.Title = "Buy bread", server: item => item.Deleted = true, mineIsLater).Outcome);
        Assert.AreEqual(expected, Resolve(mine: item => item.Deleted = true, server: item => item.Title = "Buy bread", mineIsLater).Outcome);
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow("Buy oat milk")]
    [DataRow("Buy bread")]
    public void TheChosenTitle_Should_KeepThePhotosOfBothDevices(string title)
    {
        var common = Item(1);
        var mine = Item(2, item => (item.Title, item.Photos) = ("Buy oat milk", [.. item.Photos, Photo("mine")]));
        var server = Item(3, item => (item.Title, item.Photos) = ("Buy bread", [.. item.Photos, Photo("theirs")]));

        var merged = OfflineTodoItemConflicts.Merge(new(common.Id, mine, server, common), title);

        Assert.AreEqual(title, merged.Title);
        Assert.AreSequenceEqual(new[] { "kept", "removed", "mine", "theirs" }, merged.Photos.Select(photo => photo.Id), SequenceOrder.InAnyOrder);
    }

    private static BsyncConflictResolution<OfflineTodoItemDto> Resolve(Action<OfflineTodoItemDto> mine, Action<OfflineTodoItemDto> server, bool mineIsLater = true)
    {
        return OfflineTodoItemConflicts.Resolve(new(RealMaster: Item(mineIsLater ? 2 : 3, server), AssumedMaster: Item(1), Fork: Item(mineIsLater ? 3 : 2, mine)));
    }

    private static OfflineTodoItemDto Item(int changedAt, Action<OfflineTodoItemDto>? change = null)
    {
        OfflineTodoItemDto item = new() { Id = "1", Title = "Buy milk", Photos = [Photo("kept"), Photo("removed")], UpdatedAt = new(changedAt, 0, "device") };
        change?.Invoke(item);
        return item;
    }

    private static BsyncBlobReference Photo(string id) => new(id, new string('a', 64), 1, "image/webp", $"{id}.webp");
}
