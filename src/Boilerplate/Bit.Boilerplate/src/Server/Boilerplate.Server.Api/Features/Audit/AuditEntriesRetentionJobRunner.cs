namespace Boilerplate.Server.Api.Features.Audit;

/// <summary>Deletes the activity log's rows older than <see cref="ServerApiSettings.AuditRetention"/>, the only way a row goes.</summary>
public partial class AuditEntriesRetentionJobRunner
{
    public const string RecurringJobId = nameof(AuditEntriesRetentionJobRunner);

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    [AutoInject] private ILogger<AuditEntriesRetentionJobRunner> logger = default!;

    public async Task EnforceRetention(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow() - serverApiSettings.AuditRetention;

        var deletedCount = await dbContext.AuditEntries
            .Where(e => e.At < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        if (deletedCount > 0)
        {
            logger.LogInformation("Deleted {DeletedCount} activity log row(s) past their retention.", deletedCount);
        }
    }
}
