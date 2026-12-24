using System.Data.Common;
using Bit.Bsync;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Boilerplate.Shared.Features.Todo;

namespace Boilerplate.Server.Api.Features.Todo;

/// <summary>
/// Saves the photos of a to-do item a device sent, once <paramref name="itemsHandler"/> has saved the item, in the same transaction.
/// </summary>
public class OfflineTodoItemPhotosWriteHandler(IBsyncWriteHandler<OfflineTodoItemDto> itemsHandler, Func<DbConnection, AppDbContext> createDbContext) : IBsyncWriteHandler<OfflineTodoItemDto>
{
    public async ValueTask<BsyncWriteDecision<OfflineTodoItemDto>> HandleAsync(BsyncWriteContext<OfflineTodoItemDto> write, CancellationToken cancellationToken)
    {
        var dto = write.Submitted;
        var userId = Guid.Parse(write.Caller.Scope);

        await using var dbContext = createDbContext(write.Connection!);
        await dbContext.Database.UseTransactionAsync(write.Transaction, cancellationToken);

        // Read first: a deleted item takes its photos' rows with it.
        var savedPhotos = await dbContext.TodoItemPhotos.Where(photo => photo.TodoItemId == dto.Id).ToArrayAsync(cancellationToken);

        var decision = await itemsHandler.HandleAsync(write, cancellationToken);

        if (decision.Kind is not BsyncWriteDecisionKind.Accept)
            return decision;

        var removedPhotos = savedPhotos.Where(photo => dto.Deleted || dto.Photos.Exists(p => p.Id == photo.Id) is false).ToArray();

        if (dto.Deleted is false)
        {
            dbContext.TodoItemPhotos.RemoveRange(removedPhotos);

            foreach (var photo in dto.Photos.ExceptBy(savedPhotos.Select(photo => photo.Id), photo => photo.Id))
            {
                if (await dbContext.SyncedFiles.AnyAsync(file => file.UserId == userId && file.Sha256 == photo.Sha256 && file.Size == photo.Size, cancellationToken) is false)
                    return BsyncWriteDecision<OfflineTodoItemDto>.RetryLater(BsyncPushErrorCodes.DependencyMissing); // Its bytes aren't here yet.

                await dbContext.TodoItemPhotos.AddAsync(new() { TodoItemId = dto.Id, Id = photo.Id, Sha256 = photo.Sha256, Size = photo.Size, ContentType = photo.ContentType, FileName = photo.FileName }, cancellationToken);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var now = dbContext.GetService<TimeProvider>().GetUtcNow();

        foreach (var photo in removedPhotos)
        {
            await dbContext.SyncedFiles
                .Where(file => file.UserId == userId && file.Sha256 == photo.Sha256)
                .ExecuteUpdateAsync(setters => setters.SetProperty(file => file.LastUsedOn, now), cancellationToken);
        }

        return decision;
    }
}
