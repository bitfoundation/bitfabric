namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// The Workbench's public link in this circuit. Only this computer, in dev mode, asks an agent for one, names who may open
/// it, and stops it; nobody else sees the Share button.
/// </summary>
public sealed partial class WorkbenchReviewSession
{
    public WorkbenchShareLink? ShareLink { get; private set; }

    /// <summary>Whether the circuit's request was made on this computer, the only place the Share button shows.</summary>
    public bool IsOnThisMachine => Access.IsLocal;

    /// <summary>
    /// Whether an agent can take a request: in dev mode, with an agent that waited on the review, or on a task that isn't
    /// over, within the last two minutes.
    /// </summary>
    public bool IsAgentConnected => CanWrite && HasCaughtUp && (presence.Agents.Length > 0 || Tasks.Any(task => task.IsFinished is false && task.IsAgentActive));

    /// <summary>Whether this circuit's share dialog is open. It opens by itself once the link asked for here is ready, on whatever section the user is.</summary>
    public bool IsShareDialogOpen { get; private set; }

    // A request written before the server's copy arrived can lose to the links that copy still remembers, and be gone without a word.
    private bool HasCaughtUp => document is { Sync: null or { LastSyncedAt: not null } };

    // The link this circuit asked for, until it is ready.
    private string? shareAskedHere;

    /// <summary>
    /// Asks a connected agent for a link to the Workbench at the address the browser has it at, open only to the allowed
    /// addresses; false when this circuit may not, no agent is connected, a link is already live or being stopped, or an address
    /// isn't one.
    /// </summary>
    public bool RequestShare(string address, IReadOnlyList<string> allowedMail, string by)
    {
        if (document is null || IsAgentConnected is false || ShareLink is { IsLive: true } or { Status: WorkbenchShareStatus.Stopping } || WorkbenchShareDocument.ParseAllowedMail(string.Join(',', allowedMail)) is not { } allowed)
            return false;

        var id = Guid.NewGuid().ToString("N")[..12];
        var requested = false;

        document.Transact(_ => requested = WorkbenchShareDocument.Request(document.GetMap(WorkbenchShareDocument.MapName), id, address, allowed, by), null);

        if (requested)
        {
            shareAskedHere = id;
        }

        return requested;
    }

    /// <summary>Drops a request no agent took or one that failed, and asks the agent that made a link to stop it.</summary>
    public void StopShare()
    {
        if (CanWrite)
        {
            document?.Transact(_ => WorkbenchShareDocument.Stop(document.GetMap(WorkbenchShareDocument.MapName)), null);
        }
    }

    /// <summary>
    /// Drops a link whose agent is gone before it stopped it, so a new one can be made; the bit share behind it may still run.
    /// </summary>
    public void ForgetShare()
    {
        if (CanWrite && ShareLink is { } link)
        {
            document?.Transact(_ => WorkbenchShareDocument.Remove(document.GetMap(WorkbenchShareDocument.MapName), link.Id), null);
        }
    }

    public void ShowShareDialog(bool open)
    {
        if (IsShareDialogOpen == open)
            return;

        IsShareDialogOpen = open;
        Changed?.Invoke();
    }

    private void RefreshShare()
    {
        ShareLink = document is null ? null : WorkbenchShareDocument.Read(document.GetMap(WorkbenchShareDocument.MapName));

        if (ShareLink is { Status: WorkbenchShareStatus.Ready } link && link.Id == shareAskedHere)
        {
            shareAskedHere = null;
            IsShareDialogOpen = true;
        }
    }
}
