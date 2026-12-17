namespace Boilerplate.Shared.Features.BackgroundJobs.Dtos;

public partial class BackgroundJobStateChangeDto
{
    /// <summary>Hangfire's name for the state, such as <c>Failed</c> or <c>Awaiting</c>.</summary>
    public string State { get; set; } = default!;

    public DateTimeOffset At { get; set; }

    public string? Reason { get; set; }

    /// <summary>What Hangfire kept with it: a failure's exception details, a server's name, a duration.</summary>
    public Dictionary<string, string?> Data { get; set; } = [];
}
