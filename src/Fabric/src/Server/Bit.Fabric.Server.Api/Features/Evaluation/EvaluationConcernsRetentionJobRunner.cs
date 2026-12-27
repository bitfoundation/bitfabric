namespace Bit.Fabric.Server.Api.Features.Evaluation;

/// <summary>Deletes what is kept of an evaluation three months after it was asked, the period the privacy notice gives (TermsPage.razor).</summary>
public partial class EvaluationConcernsRetentionJobRunner
{
    public const string RecurringJobId = nameof(EvaluationConcernsRetentionJobRunner);

    public const int RetentionMonths = 3;

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private ILogger<EvaluationConcernsRetentionJobRunner> logger = default!;

    public async Task EnforceRetention(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().AddMonths(-RetentionMonths);

        var deletedCount = await dbContext.EvaluationConcerns
            .Where(concern => concern.CreatedOn < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        if (deletedCount > 0)
        {
            logger.LogInformation("Deleted the concerns of {DeletedCount} evaluation(s) past their retention.", deletedCount);
        }
    }
}
