using Bit.Bsync;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Shared.Features.OfflineSync;

namespace Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

/// <summary>
/// Decides what stays when two devices changed the same to-do item while one of them was offline. Changes to different
/// parts of it are merged, and photos added on either device all stay.
/// </summary>
public static class OfflineTodoItemConflicts
{
    private static readonly BsyncThreeWayMergeOptions mergeOptions = new() { Sets = new HashSet<string> { "/photos" } };

    public static BsyncConflictResolution<OfflineTodoItemDto> Resolve(BsyncConflictContext<OfflineTodoItemDto> context)
    {
        var (mine, server) = (context.Fork, context.RealMaster);
        var mineIsLater = mine.UpdatedAt > server.UpdatedAt;

        // Deleted on one device and changed on the other: the later of the two stays.
        if (context.AssumedMaster is null || Merge(context.AssumedMaster, mine, server) is not { } merge || merge.Conflicts.Contains(BsyncThreeWayMerge.DeletionConflict))
            return mineIsLater ? BsyncConflictResolution<OfflineTodoItemDto>.KeepFork() : BsyncConflictResolution<OfflineTodoItemDto>.AcceptMaster();

        if (merge.Conflicts.Contains("/title"))
        {
            // Two different titles: OfflineTodoList asks the user which one to keep.
            // To keep the later one without asking, replace this return with:
            // if (mineIsLater) merge.Merged.Title = mine.Title;
            return BsyncConflictResolution<OfflineTodoItemDto>.Defer();
        }

        return merge.SameAsServer ? BsyncConflictResolution<OfflineTodoItemDto>.AcceptMaster() : BsyncConflictResolution<OfflineTodoItemDto>.Resolve(merge.Merged);
    }

    /// <summary>The item with the title the user chose, and everything else both devices changed.</summary>
    public static OfflineTodoItemDto Merge(BsyncDocumentConflict<OfflineTodoItemDto> conflict, string? title)
    {
        var item = Merge(conflict.Base ?? conflict.Server, conflict.Local, conflict.Server).Merged;
        item.Title = title;
        return item;
    }

    private static BsyncThreeWayMergeResult<OfflineTodoItemDto> Merge(OfflineTodoItemDto common, OfflineTodoItemDto mine, OfflineTodoItemDto server)
        => BsyncThreeWayMerge.Merge(common, mine, server, OfflineSyncJsonContext.Default.OfflineTodoItemDto, mergeOptions);
}
