using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Bsync;
using Boilerplate.Server.Api.Features.PersonalData;

namespace Boilerplate.Server.Api.Features.OfflineSync;

/// <summary>
/// What syncing keeps besides the items themselves: their copies for the user's other devices, and the files.
/// </summary>
public partial class OfflineSyncPersonalDataSource : IPersonalDataSource
{
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private IBsyncBlobStore filesStore = default!;
    [AutoInject] private ILogger<OfflineSyncPersonalDataSource> logger = default!;

    private string[] filesToErase = [];

    public string Key => "syncedFiles";

    public int Order => 61;

    public string Purpose => "Bringing the photos of your to-do items to all your devices.";

    public string Retention => $"For as long as an item has the photo, and up to {OfflineSyncRetentionJobRunner.OfflineHorizon.TotalDays} days after, for a device that was offline meanwhile. Deleting your account deletes them at once.";

    public string? Notes => "The photos your items have now are in the todoItems folder. The files here are the ones no item has any more.";

    public PersonalDataErasure Erasure => PersonalDataErasure.ErasureService;

    public async Task<JsonNode?> Export(Guid userId, CancellationToken cancellationToken)
    {
        var files = await dbContext.SyncedFiles
            .Where(file => file.UserId == userId)
            .OrderBy(file => file.LastUsedOn)
            .Select(file => new { file.Sha256, file.Size, file.LastUsedOn })
            .ToArrayAsync(cancellationToken);

        return JsonSerializer.SerializeToNode(files, IPersonalDataSource.SerializerOptions);
    }

    public async Task<PersonalDataFile[]> ExportFiles(Guid userId, CancellationToken cancellationToken)
    {
        var hashes = await dbContext.SyncedFiles
            .Where(file => file.UserId == userId
                && dbContext.TodoItemPhotos.Any(photo => photo.Sha256 == file.Sha256 && photo.TodoItem!.UserId == userId) == false)
            .Select(file => file.Sha256)
            .ToArrayAsync(cancellationToken);

        List<PersonalDataFile> files = [];

        foreach (var hash in hashes)
        {
            if (await filesStore.ExistsAsync(hash, cancellationToken) is false)
                continue;

            files.Add(new(hash, async ct => (await filesStore.OpenReadAsync(hash, ct))!));
        }

        return [.. files];
    }

    public async Task PrepareErase(PersonalDataErasureContext context, CancellationToken cancellationToken)
    {
        filesToErase = await dbContext.SyncedFiles
            .Where(file => file.UserId == context.UserId)
            .Select(file => file.Sha256)
            .ToArrayAsync(cancellationToken);
    }

    public async Task Erase(PersonalDataErasureContext context, CancellationToken cancellationToken)
    {
        var scope = context.UserId.ToString();
        var feeds = dbContext.Set<BsyncFeedRow>().Where(feed => feed.Scope == scope);

        await dbContext.Set<BsyncDocumentRow>().Where(row => feeds.Any(feed => feed.FeedId == row.FeedId)).ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<BsyncReceiptRow>().Where(row => feeds.Any(feed => feed.FeedId == row.FeedId)).ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<BsyncDocumentAccessRow>().Where(row => feeds.Any(feed => feed.FeedId == row.FeedId)).ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<BsyncHeadSampleRow>().Where(row => feeds.Any(feed => feed.FeedId == row.FeedId)).ExecuteDeleteAsync(cancellationToken);
        await feeds.ExecuteDeleteAsync(cancellationToken);

        await dbContext.SyncedFiles.Where(file => file.UserId == context.UserId).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task ErasePublished(PersonalDataErasureContext context, CancellationToken cancellationToken)
    {
        foreach (var hash in filesToErase)
        {
            try
            {
                if (await dbContext.SyncedFiles.AnyAsync(file => file.Sha256 == hash, cancellationToken))
                    continue; // Another user uploaded the same file.

                await filesStore.DeleteAsync(hash, cancellationToken);
            }
            catch (Exception exp)
            {
                // OfflineSyncRetentionJobRunner deletes it later, as no row names it any more.
                logger.LogError(exp, "User {UserId} was erased, but the synced file {Sha256} could not be deleted yet.", context.UserId, hash);
            }
        }
    }
}
