using System.Runtime.CompilerServices;
using Bit.Bsync;
using FluentStorage.Storage;

namespace Boilerplate.Server.Api.Features.OfflineSync;

/// <summary>
/// Keeps the synced files in the app's own file storage, named by their SHA-256.
/// </summary>
/// <param name="uploadsInProgressFolder">
/// Where the chunks of an upload wait on the server's disk, until the last one arrives and its hash is checked. Servers
/// that run side by side need to share it.
/// </param>
public partial class SyncedFilesStore(IStore blobStorage, string uploadsInProgressFolder)
    : BsyncStagedBlobStore(new BsyncFileSystemBlobStore(uploadsInProgressFolder))
{
    /// <summary>Each environment's own, as the clean-up deletes the files its database doesn't know, and environments may share a storage.</summary>
    private static string FolderPath => $"offline-sync/{AppEnvironment.Current}";

    private static string GetPath(string sha256) => $"{FolderPath}/{ObjectKey(sha256)}";

    protected override async Task WriteAsync(string sha256, Stream content, CancellationToken cancellationToken)
    {
        await blobStorage.SetObject(GetPath(sha256), content, "application/octet-stream", cancellationToken: cancellationToken);
    }

    public override async Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default)
    {
        return await blobStorage.ObjectExists(GetPath(sha256), cancellationToken);
    }

    public override async Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default)
    {
        var path = GetPath(sha256);

        if (await blobStorage.ObjectExists(path, cancellationToken) is false
            || await blobStorage.OpenRead(path, cancellationToken) is not { } stream)
            return null;

        if (stream.CanSeek)
            return stream;

        await stream.DisposeAsync();

        return await blobStorage.OpenSeekable(path, cancellationToken: cancellationToken); // A download resumes with a range request.
    }

    public override async IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var items = await blobStorage.ListObjects(new StorageListOptions { FolderPath = FolderPath, Recurse = true }, cancellationToken);

        foreach (var item in items.Where(item => item.IsFile && IsSha256(item.Name)))
        {
            yield return (item.Name, item.DateModified ?? item.DateCreated ?? DateTimeOffset.UtcNow);
        }
    }

    public override async Task DeleteAsync(string sha256, CancellationToken cancellationToken = default)
    {
        await blobStorage.DeleteObjects([GetPath(sha256)], cancellationToken);
    }
}
