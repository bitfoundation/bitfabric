namespace Boilerplate.Shared.Features.BackgroundJobs;

/// <summary>The states the Background jobs page lists, in the order it shows them.</summary>
public enum BackgroundJobState
{
    Enqueued = 0,
    Scheduled = 1,
    Processing = 2,
    Succeeded = 3,
    Failed = 4,
    Deleted = 5
}
