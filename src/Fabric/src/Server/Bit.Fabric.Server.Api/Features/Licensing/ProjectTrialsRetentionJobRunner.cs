namespace Bit.Fabric.Server.Api.Features.Licensing;

/// <summary>
/// Deletes the trial of a project that never got a license, <see cref="LicensingOptions.TrialRetentionMonths"/> after it was
/// asked for, once it has ended: long enough to license the project. A licensed project's trial stays, with its license.
/// </summary>
public partial class ProjectTrialsRetentionJobRunner
{
    public const string RecurringJobId = nameof(ProjectTrialsRetentionJobRunner);

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    [AutoInject] private ILogger<ProjectTrialsRetentionJobRunner> logger = default!;

    public async Task EnforceRetention(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var issuedBefore = now.AddMonths(-serverApiSettings.Licensing.TrialRetentionMonths);

        var licensed = dbContext.IssuedLicenses.IgnoreQueryFilters()
            .Where(license => license.Project!.BitProjectId != null)
            .Select(license => license.Project!.BitProjectId!.Value);

        var deletedCount = await dbContext.ProjectTrials
            .Where(trial => trial.IssuedOn < issuedBefore && trial.ExpiresOn < now && licensed.Contains(trial.Id) == false)
            .ExecuteDeleteAsync(cancellationToken);

        if (deletedCount > 0)
        {
            logger.LogInformation("Deleted {DeletedCount} trial(s) of projects that were never licensed.", deletedCount);
        }
    }
}
