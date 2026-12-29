namespace Boilerplate.Server.Api.Features.Caching;

public static class PendingCachePurgeExtensions
{
    /// <summary>
    /// Leaves the purge to <see cref="CachePurgeJobRunner"/>, in the same save as the caller's change, so neither happens
    /// without the other. A change that can't wait for the job's next run calls <see cref="ResponseCacheService.PurgeNow"/>
    /// after the save.
    /// </summary>
    public static async Task PurgeOnceSaved(this AppDbContext dbContext, string[] cacheTags, CancellationToken cancellationToken)
    {
        await dbContext.PendingCachePurges.AddRangeAsync(cacheTags.Distinct().Select(tag => new PendingCachePurge { Tag = tag }), cancellationToken);
    }
}
