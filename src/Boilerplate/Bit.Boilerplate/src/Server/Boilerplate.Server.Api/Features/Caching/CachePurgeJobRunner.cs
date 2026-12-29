using Hangfire;

namespace Boilerplate.Server.Api.Features.Caching;

/// <summary>
/// Purges what the changes since its last run made stale, all in as few requests as the CDN takes: a purge for each change
/// would pass Cloudflare's limit of requests on a busy day. <see cref="ResponseCacheService.PurgeNow"/> starts a run at once
/// for what must not wait, and the recurring one takes over whatever is left, a purge the CDN refused among it.
/// </summary>
public partial class CachePurgeJobRunner
{
    public const string RecurringJobId = nameof(CachePurgeJobRunner);

    public const string Every5Minutes = "*/5 * * * *";

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;
    [AutoInject] private ILogger<CachePurgeJobRunner> logger = default!;

    [AutomaticRetry(Attempts = 0) /*The next run takes over the rows a refused request leaves.*/]
    public async Task PurgePending(CancellationToken cancellationToken)
    {
        var runId = Guid.NewGuid();

        // A change saved from here on adds a row this run doesn't own, so the next one purges it.
        if (await dbContext.PendingCachePurges.ExecuteUpdateAsync(setters => setters.SetProperty(purge => purge.RunId, runId), cancellationToken) is 0)
            return;

        var tags = await dbContext.PendingCachePurges
            .Where(purge => purge.RunId == runId)
            .Select(purge => purge.Tag!)
            .Distinct()
            .ToArrayAsync(cancellationToken);

        foreach (var chunk in tags.Chunk(ResponseCacheService.MaxTagsPerRequest))
        {
            await responseCacheService.PurgeAndWait(chunk, cancellationToken);

            // One tag per statement: MySQL's provider can't map a Contains over a list.
            foreach (var tag in chunk)
            {
                await dbContext.PendingCachePurges.Where(purge => purge.RunId == runId && purge.Tag == tag).ExecuteDeleteAsync(cancellationToken);
            }
        }

        logger.LogInformation("Purged {TagsCount} cache tag(s).", tags.Length);
    }
}
