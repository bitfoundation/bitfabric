namespace Boilerplate.Shared.Features.BackgroundJobs.Dtos;

/// <summary>The counts at the top of the Background jobs page, with the queues and the servers that run them.</summary>
public partial class BackgroundJobsOverviewDto
{
    public long Enqueued { get; set; }

    public long Scheduled { get; set; }

    public long Processing { get; set; }

    public long Succeeded { get; set; }

    public long Failed { get; set; }

    public long Deleted { get; set; }

    public long Recurring { get; set; }

    /// <summary>The failed jobs Hangfire will try again by itself.</summary>
    public long Retries { get; set; }

    public List<BackgroundJobQueueDto> Queues { get; set; } = [];

    public List<BackgroundJobServerDto> Servers { get; set; } = [];

    public long CountOf(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Enqueued => Enqueued,
        BackgroundJobState.Scheduled => Scheduled,
        BackgroundJobState.Processing => Processing,
        BackgroundJobState.Succeeded => Succeeded,
        BackgroundJobState.Failed => Failed,
        _ => Deleted
    };
}
