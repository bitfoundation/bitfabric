using System.Text.Json.Serialization;

namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>What was typed in one field and not sent yet, with the options picked beside it and, for a new comment, its spot.</summary>
public sealed record WorkbenchDraft(string Key)
{
    public string? Text { get; init; }

    public string[] Picked { get; init; } = [];

    public WorkbenchDraftPin? Pin { get; init; }

    [JsonIgnore] public bool IsEmpty => string.IsNullOrEmpty(Text) && Picked.Length == 0 && Pin is null;

    /// <summary>The key of the new comment on a page.</summary>
    public static string Comment(string pageKey) => $"comment/{pageKey}";

    /// <summary>The key of the reply to a comment.</summary>
    public static string Reply(string threadId) => $"reply/{threadId}";

    /// <summary>The key of the message to a task's agent.</summary>
    public static string Message(string taskId) => $"message/{taskId}";

    /// <summary>The key of the answer to a task's question.</summary>
    public static string Answer(string taskId, string askId) => $"answer/{taskId}/{askId}";
}

/// <summary>
/// The spot a new comment is written for: the view it was pinned in and that view's settings at that moment, so the comment
/// can be sent after the view is closed.
/// </summary>
public sealed record WorkbenchDraftPin(string PaneId, string Query, WorkbenchReviewAnchor Anchor)
{
    /// <summary>The view's stores at that moment, for the comment's screenshot; too big to save, so a reload loses them.</summary>
    [JsonIgnore] public string? State { get; init; }
}
