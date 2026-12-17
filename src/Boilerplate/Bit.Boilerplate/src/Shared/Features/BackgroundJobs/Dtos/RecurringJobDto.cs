namespace Boilerplate.Shared.Features.BackgroundJobs.Dtos;

public partial class RecurringJobDto
{
    public string Id { get; set; } = default!;

    public string? Name { get; set; }

    public string Cron { get; set; } = default!;

    public string? TimeZone { get; set; }

    public string? Queue { get; set; }

    public DateTimeOffset? LastExecution { get; set; }

    public string? LastJobId { get; set; }

    /// <summary>Hangfire's name for the state its last run is in.</summary>
    public string? LastJobState { get; set; }

    public DateTimeOffset? NextExecution { get; set; }

    /// <summary>What stops it from being scheduled, such as a method that no longer exists.</summary>
    public string? Error { get; set; }
}
