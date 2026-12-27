namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>A message in a comment's thread, from the reviewer or from the agent.</summary>
public sealed record WorkbenchReviewMessage(bool FromAgent, string Author, string Text, DateTimeOffset At)
{
    /// <summary>Whether a guest wrote it, in a browser elsewhere an invite link was opened in; the author is only a name they typed.</summary>
    public bool IsGuest { get; init; }
}
