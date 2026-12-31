using Bit.Bsync;

namespace Boilerplate.Server.Api.Features.OfflineSync;

/// <summary>
/// Deletes what the server keeps only for devices that are offline: which items were deleted, and the files no item has
/// any more. A device that stays offline for longer than <see cref="OfflineHorizon"/> gets everything again.
/// </summary>
public partial class OfflineSyncRetentionJobRunner
{
    public const string RecurringJobId = nameof(OfflineSyncRetentionJobRunner);

    public static readonly TimeSpan OfflineHorizon = TimeSpan.FromDays(45);

    /// <summary>For how long an upload that stopped can continue. After that it starts again.</summary>
    public static readonly TimeSpan UnfinishedUploadRetention = TimeSpan.FromDays(1);

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private IBsyncBlobStore filesStore = default!;
    [AutoInject] private IEnumerable<IBsyncRetentionTarget> collections = default!;
    [AutoInject] private ILogger<OfflineSyncRetentionJobRunner> logger = default!;

    public async Task EnforceRetention(CancellationToken cancellationToken)
    {
        await new BsyncRetention(new() { MaxOfflineHorizon = OfflineHorizon, TimeProvider = timeProvider }, collections).RunOnceAsync(cancellationToken);

        var unusedSince = timeProvider.GetUtcNow() - OfflineHorizon;

        await SyncedFile.GetUnused(dbContext)
            .Where(file => file.LastUsedOn < unusedSince)
            .ExecuteDeleteAsync(cancellationToken);

        var uploads = await filesStore.PurgePartialsAsync(timeProvider.GetUtcNow() - UnfinishedUploadRetention, cancellationToken);

        var (files, _) = await BsyncBlobCollector.CollectAsync(filesStore, async ct =>
            (await dbContext.SyncedFiles.Select(file => file.Sha256).Distinct().ToArrayAsync(ct)).ToHashSet(), OfflineHorizon, timeProvider, cancellationToken);

        if (files + uploads > 0)
        {
            logger.LogInformation("Deleted {FilesCount} synced file(s) no item has any more, and {UploadsCount} upload(s) that never finished.", files, uploads);
        }
    }
}
