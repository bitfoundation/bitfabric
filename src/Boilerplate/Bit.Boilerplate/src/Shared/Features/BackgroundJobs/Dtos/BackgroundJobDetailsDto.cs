namespace Boilerplate.Shared.Features.BackgroundJobs.Dtos;

public partial class BackgroundJobDetailsDto
{
    public string Id { get; set; } = default!;

    public string? Name { get; set; }

    /// <summary>Null when its state is one the page doesn't list, such as awaiting another job.</summary>
    public BackgroundJobState? State { get; set; }

    public string? Queue { get; set; }

    public DateTimeOffset? CreatedAt { get; set; }

    /// <summary>When Hangfire deletes it: a finished job is kept for a while, a failed one until it's retried or deleted.</summary>
    public DateTimeOffset? ExpireAt { get; set; }

    public string[] Arguments { get; set; } = [];

    /// <summary>Newest first.</summary>
    public List<BackgroundJobStateChangeDto> History { get; set; } = [];

    /// <summary>Why its type or method couldn't be loaded, when it couldn't.</summary>
    public string? LoadError { get; set; }
}
