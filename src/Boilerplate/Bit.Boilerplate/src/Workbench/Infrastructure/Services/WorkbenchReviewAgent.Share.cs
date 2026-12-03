namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// What the agent does with the Workbench's public link over HTTP: it finds the user's request in the answers of its waits,
/// takes it, sends the link bit share made or what went wrong, and says when the link has stopped.
/// </summary>
public sealed partial class WorkbenchReviewAgent
{
    public async Task<WorkbenchShareLink?> GetShare(CancellationToken cancellationToken)
    {
        return await Host.ReadAsync(WorkbenchReviewDocument.Id, document => WorkbenchShareDocument.Read(document.GetMap(WorkbenchShareDocument.MapName)), cancellationToken);
    }

    public Task<bool> ClaimShare(string agentName, string id, CancellationToken cancellationToken)
    {
        return EditShare(share => WorkbenchShareDocument.Claim(share, id, agentName), cancellationToken);
    }

    public Task<bool> CompleteShare(string agentName, string id, string? url, string? error, CancellationToken cancellationToken)
    {
        return EditShare(share => WorkbenchShareDocument.Complete(share, id, agentName, url, error), cancellationToken);
    }

    public Task<bool> RemoveShare(string id, CancellationToken cancellationToken)
    {
        return EditShare(share => WorkbenchShareDocument.Remove(share, id), cancellationToken);
    }

    /// <summary>
    /// The request a wait hands the agent: one that waits for an agent, to make the link or to stop it, made after the
    /// cursor, whatever pages the agent listens for.
    /// </summary>
    public static WorkbenchShareLink? FreshShare(WorkbenchShareLink? share, long since) => share is { IsPending: true } && share.Sequence > since ? share : null;

    private async Task<bool> EditShare(Func<Bit.Bcrdt.BcrdtMap, bool> edit, CancellationToken cancellationToken)
    {
        var done = false;

        await Host.EditAsync(WorkbenchReviewDocument.Id, document => done = edit(document.GetMap(WorkbenchShareDocument.MapName)), cancellationToken);

        return done;
    }
}
