namespace Boilerplate.Shared.Features.BackgroundJobs;

/// <summary>What <see cref="IBackgroundJobsController.GetHistory"/> covers: the last 24 hours by hour, or the last 7 days by day.</summary>
public enum BackgroundJobsPeriod
{
    Day = 0,
    Week = 1
}
