namespace Boilerplate.Shared.Features.BackgroundJobs.Dtos;

/// <summary>A row of the Background jobs page's list.</summary>
public partial class BackgroundJobDto
{
    public string Id { get; set; } = default!;

    public BackgroundJobState State { get; set; }

    /// <summary>The class and method it runs, such as <c>EmailServiceJobsRunner.SendEmailJob</c>; null when its type can't be loaded.</summary>
    public string? Name { get; set; }

    public string? Queue { get; set; }

    /// <summary>When it reached its state; for a scheduled job, when it runs.</summary>
    public DateTimeOffset? At { get; set; }

    /// <summary>How long a succeeded job ran.</summary>
    public TimeSpan? Duration { get; set; }

    /// <summary>A failed job's exception type and message.</summary>
    public string? Error { get; set; }
}
