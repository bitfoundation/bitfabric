namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>
/// The agent last seen on the review, the comment it works on, and when; it counts as online for two minutes. Seeing the
/// same agent again is written to the document at most every 30 seconds, so an agent that waits often doesn't grow it.
/// </summary>
public sealed record WorkbenchReviewAgentInfo(string Name, string? ThreadId, DateTimeOffset At)
{
    public static readonly TimeSpan OnlineFor = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan RecordedEvery = TimeSpan.FromSeconds(30);

    public bool IsActive => DateTimeOffset.UtcNow - At < OnlineFor;
}
