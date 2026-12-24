using Bit.Bsync;

namespace Boilerplate.Server.Api.Features.OfflineSync;

/// <summary>
/// Each user reads only the files their own devices uploaded, so knowing the hash of someone else's file gives nothing.
/// </summary>
public partial class SyncedFilesAccess : IBsyncBlobAccess
{
    /// <summary>What the files of one user may take, thousands of photos of the size the app sends.</summary>
    public const long MaxSizePerUserBytes = 2L * 1024 * 1024 * 1024;

    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private IDbContextFactory<AppDbContext> dbContextFactory = default!;

    public async Task<bool> HoldsAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default)
    {
        var userId = Guid.Parse(caller.Scope);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.SyncedFiles.AnyAsync(file => file.UserId == userId && file.Sha256 == sha256, cancellationToken);
    }

    public Task<bool> CanReadAsync(BsyncCallContext caller, string sha256, CancellationToken cancellationToken = default)
        => HoldsAsync(caller, sha256, cancellationToken);

    public async ValueTask<bool> HasRoomAsync(BsyncCallContext caller, long size, CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(caller.Scope);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.SyncedFiles.Where(file => file.UserId == userId).SumAsync(file => file.Size, cancellationToken) + size <= MaxSizePerUserBytes;
    }

    public async Task RecordAsync(BsyncCallContext caller, string sha256, long size, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var userId = Guid.Parse(caller.Scope);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        if (await dbContext.SyncedFiles
            .Where(file => file.UserId == userId && file.Sha256 == sha256)
            .ExecuteUpdateAsync(setters => setters.SetProperty(file => file.LastUsedOn, now), cancellationToken) > 0)
            return;

        await dbContext.SyncedFiles.AddAsync(new() { UserId = userId, Sha256 = sha256, Size = size, LastUsedOn = now }, cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (cancellationToken.IsCancellationRequested is false)
        {
            // Two devices of the user can finish the same photo at once; the other one's row says the same.
            if (await HoldsAsync(caller, sha256, cancellationToken) is false)
                throw;
        }
    }
}
