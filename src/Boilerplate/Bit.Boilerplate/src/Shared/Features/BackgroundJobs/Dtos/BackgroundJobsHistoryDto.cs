namespace Boilerplate.Shared.Features.BackgroundJobs.Dtos;

/// <summary>How many jobs succeeded and failed in each hour or day, oldest first.</summary>
public partial class BackgroundJobsHistoryDto
{
    public DateTimeOffset[] Starts { get; set; } = [];

    public long[] Succeeded { get; set; } = [];

    public long[] Failed { get; set; } = [];
}
