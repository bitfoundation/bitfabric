namespace Boilerplate.Shared.Features.BackgroundJobs.Dtos;

/// <summary>A Hangfire server: one in each instance of the api that runs jobs.</summary>
public partial class BackgroundJobServerDto
{
    public string Name { get; set; } = default!;

    public int Workers { get; set; }

    public string[] Queues { get; set; } = [];

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? Heartbeat { get; set; }
}
