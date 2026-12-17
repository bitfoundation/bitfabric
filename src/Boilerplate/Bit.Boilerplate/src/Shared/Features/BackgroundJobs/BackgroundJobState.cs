namespace Boilerplate.Shared.Features.BackgroundJobs;

/// <summary>The states the Background jobs page lists, in the order it shows them.</summary>
public enum BackgroundJobState
{
    Enqueued,
    Scheduled,
    Processing,
    Succeeded,
    Failed,
    Deleted
}
