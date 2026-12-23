using Bit.Bsync;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Boilerplate.Shared.Features.Todo;

namespace Boilerplate.Server.Api.Features.Todo;

/// <summary>
/// Saves the to-do items the devices push, in the transaction that records them for the user's other devices. Its answer
/// decides what they get: an item it refuses stays on the device that sent it, with the reason.
/// What the server itself changes has to be published to the devices too: the <see cref="IBsyncAuthority{TDocument}"/> is
/// their <see cref="IBsyncPublisher{TDocument}"/>.
/// </summary>
public class OfflineTodoItemWriteHandler(Func<AppDbContext> createDbContext) : IBsyncWriteHandler<OfflineTodoItemDto>
{
    public async ValueTask<BsyncWriteDecision<OfflineTodoItemDto>> HandleAsync(BsyncWriteContext<OfflineTodoItemDto> write, CancellationToken cancellationToken)
    {
        var dto = write.Submitted;
        var userId = Guid.Parse(write.Caller.Scope);

        if (IsValid(dto) is false)
            return BsyncWriteDecision<OfflineTodoItemDto>.Reject(BsyncPushErrorCodes.Invalid);

        await using var dbContext = createDbContext();
        dbContext.Database.SetDbConnection(write.Connection);
        await dbContext.Database.UseTransactionAsync(write.Transaction, cancellationToken);

        var item = await dbContext.TodoItems
            .Include(item => item.Photos)
            .FirstOrDefaultAsync(item => item.Id == dto.Id, cancellationToken);

        if (item is not null && item.UserId != userId)
            return BsyncWriteDecision<OfflineTodoItemDto>.Reject(BsyncPushErrorCodes.Forbidden);

        var removedPhotos = item?.Photos.Where(photo => dto.Deleted || dto.Photos.Exists(p => p.Id == photo.Id) is false).ToArray() ?? [];

        if (dto.Deleted)
        {
            if (item is not null)
            {
                dbContext.TodoItems.Remove(item);
            }

            // The other devices need only its id to delete it.
            dto.Title = null;
            dto.Photos = [];
            dto.Unknown = null;
        }
        else
        {
            if (item is null)
            {
                item = new() { Id = dto.Id, UserId = userId };
                await dbContext.TodoItems.AddAsync(item, cancellationToken);
            }

            item.Title = dto.Title;
            item.IsDone = dto.IsDone;
            item.Photos.RemoveAll(removedPhotos.Contains);

            foreach (var photo in dto.Photos.Where(photo => item.Photos.Exists(p => p.Id == photo.Id) is false))
            {
                if (await dbContext.SyncedFiles.AnyAsync(file => file.UserId == userId && file.Sha256 == photo.Sha256 && file.Size == photo.Size, cancellationToken) is false)
                    return BsyncWriteDecision<OfflineTodoItemDto>.RetryLater(BsyncPushErrorCodes.DependencyMissing); // Its bytes aren't here yet.

                item.Photos.Add(new() { Id = photo.Id, Sha256 = photo.Sha256, Size = photo.Size, ContentType = photo.ContentType, FileName = photo.FileName });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var now = dbContext.GetService<TimeProvider>().GetUtcNow();

        foreach (var photo in removedPhotos)
        {
            await dbContext.SyncedFiles
                .Where(file => file.UserId == userId && file.Sha256 == photo.Sha256)
                .ExecuteUpdateAsync(setters => setters.SetProperty(file => file.LastUsedOn, now), cancellationToken);
        }

        return BsyncWriteDecision<OfflineTodoItemDto>.Accept(dto);
    }

    private static bool IsValid(OfflineTodoItemDto dto)
    {
        return dto.Deleted
            || (string.IsNullOrWhiteSpace(dto.Title) is false
                && dto.Photos.Count <= OfflineTodoItemDto.MaxSyncedPhotosCount
                && dto.Photos.DistinctBy(photo => photo.Id).Count() == dto.Photos.Count
                && dto.Photos.TrueForAll(photo => photo.ContentType.StartsWith("image/", StringComparison.Ordinal)
                    && photo is { Id.Length: > 0 and <= 64, Sha256.Length: 64, ContentType.Length: <= 128, FileName.Length: <= 256 }));
    }
}
