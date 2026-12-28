namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>
/// An agent heard from on the review: the pages whose comments it hears, null for every page, the comment it works on, and
/// when it called last; it counts as online for two minutes.
/// </summary>
public sealed record WorkbenchReviewAgentInfo(string Name, IReadOnlySet<string>? Pages, string? ThreadId, DateTimeOffset At)
{
    public static readonly TimeSpan OnlineFor = TimeSpan.FromMinutes(2);

    public bool IsActive => DateTimeOffset.UtcNow - At < OnlineFor;

    public bool Hears(string pageKey) => Pages?.Contains(pageKey) is not false;
}
