namespace Boilerplate.Server.Api.Features.OfflineSync;

/// <summary>
/// A file one of the user's devices uploaded, such as a to-do item's photo. The bytes are in <see cref="SyncedFilesStore"/>,
/// once per content, whoever uploaded them.
/// </summary>
[Index(nameof(Sha256))]
[PrimaryKey(nameof(UserId), nameof(Sha256))]
public partial class SyncedFile
{
    public Guid UserId { get; set; }

    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }

    [MaxLength(64)]
    public string Sha256 { get; set; } = default!;

    public long Size { get; set; }

    /// <summary>
    /// When it was uploaded, or last removed from an item. A device that was offline since then can still bring it back,
    /// so <see cref="OfflineSyncRetentionJobRunner"/> counts from here.
    /// </summary>
    public DateTimeOffset LastUsedOn { get; set; }

    /// <summary>The files no item has any more. A class of items with files is asked here for its own.</summary>
    public static IQueryable<SyncedFile> GetUnused(AppDbContext dbContext)
    {
        return dbContext.SyncedFiles.Where(file => dbContext.TodoItemPhotos.Any(photo => photo.Sha256 == file.Sha256 && photo.TodoItem!.UserId == file.UserId) == false);
    }
}
