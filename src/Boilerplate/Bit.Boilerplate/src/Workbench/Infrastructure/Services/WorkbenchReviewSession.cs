using Bit.Bcrdt;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// One circuit's copy of the review document, synced through the relay: the threads, the page statuses and the agents' tasks,
/// with the agents that are online beside it. Comments can always be written: on this machine, or from a browser an invite link
/// was opened in (WorkbenchReviewers), they go into the document for the agent that connects, and from anywhere else they stay
/// in the circuit. Who saves comments also acts on the tasks. Page statuses, secrets and the public link need dev mode, for
/// requests made on this machine.
/// </summary>
public sealed partial class WorkbenchReviewSession : IAsyncDisposable
{
    [AutoInject] private IHttpContextAccessor httpContextAccessor = default!;
    [AutoInject] private IConfiguration configuration = default!;
    [AutoInject] private IBcrdtCollaborationService collaboration = default!;
    [AutoInject] private WorkbenchReviewAttachments attachments = default!;
    [AutoInject] private WorkbenchReviewPresence presence = default!;
    [AutoInject] private IStringLocalizer<WorkbenchStrings> localizer = default!;
    [AutoInject] private IJSRuntime jsRuntime = default!;

    private (bool CanWrite, bool IsLocal, string? InviteCookie)? access;
    private Task? opening;
    private BcrdtCollaborativeDocument? document;
    private Timer? agentGoneTimer;

    // A visitor's comments, which live and die with the circuit and never reach the document.
    private readonly BcrdtDocument visitorComments = new();
    private readonly Dictionary<string, string> visitorStates = [];

    /// <summary>Raised after the document changes, whoever changed it.</summary>
    public event Action? Changed;

    /// <summary>Whether this circuit may write: in dev mode, with its request from this machine, decided once per circuit.</summary>
    public bool CanWrite => Access.CanWrite;

    /// <summary>
    /// Whether this circuit's comments go into the document, where an agent finds them: on this machine, with or without dev
    /// mode, or from a reviewer elsewhere who opened an invite link.
    /// </summary>
    public bool SavesComments => Access.IsLocal || IsInvitedReviewer;

    /// <summary>
    /// Whether this circuit is a reviewer elsewhere who opened an invite link: their comments, their answers on the tasks and
    /// their picks on a board reach the agent, and they delete nothing. Checked against the current key each time, so deleting
    /// its file revokes an open circuit too.
    /// </summary>
    public bool IsInvitedReviewer => Access is { IsLocal: false, InviteCookie: { } cookie } && WorkbenchReviewers.IsInvited(cookie, configuration);

    /// <summary>Whether an agent hears this circuit and answers it: the user on this machine in dev mode, or a reviewer they invited.</summary>
    public bool ReachesAgents => CanWrite || IsInvitedReviewer;

    // Whoever writes into the document from elsewhere was invited, also when the key is replaced meanwhile.
    private bool IsGuest => Access.IsLocal is false;

    // Read together, as the request is only there when the circuit starts.
    private (bool CanWrite, bool IsLocal, string? InviteCookie) Access => access ??= httpContextAccessor.HttpContext is { } context
        ? (WorkbenchLocalRequests.CanChange(context, configuration), WorkbenchLocalRequests.IsLocal(context), context.Request.Cookies[WorkbenchReviewers.CookieName])
        : (false, false, null);

    public bool IsOpen => document is not null;

    /// <summary>The time zone the times are shown in: that of whoever views the page, who may be far from this machine, once it is known.</summary>
    public TimeZoneInfo ViewerTimeZone { get; private set; } = TimeZoneInfo.Local;

    public IReadOnlyList<WorkbenchReviewThread> Threads { get; private set; } = [];

    public IReadOnlyDictionary<string, WorkbenchPageReview> Pages { get; private set; } = new Dictionary<string, WorkbenchPageReview>();

    /// <summary>The agent that hears a page's comments, first of all one that works on them; null when none is online.</summary>
    public WorkbenchReviewAgentInfo? AgentOf(string pageKey) => presence.Agents.Where(agent => agent.Hears(pageKey)).OrderByDescending(agent => agent.ThreadId is not null).FirstOrDefault();

    /// <summary>
    /// Opens the document once per circuit, under the reviewer's name for presence; calls made meanwhile wait for the same open,
    /// and one made after it failed tries again.
    /// </summary>
    public Task Open(string reviewerName)
    {
        if (opening is { IsFaulted: true } or { IsCanceled: true })
        {
            opening = null;
        }

        return opening ??= OpenDocument(reviewerName);
    }

    private async Task OpenDocument(string reviewerName)
    {
        var id = Guid.NewGuid().ToString("N");

        document = await collaboration.OpenAsync(WorkbenchReviewDocument.Id, new() { User = new(id, reviewerName, BcrdtPresenceService.SuggestColor(id), null) }, CancellationToken.None);
        document.Changed += OnDocumentChanged;
        presence.Changed += OnAgentsChanged;
        document.Sync?.Synced += OnAgentsChanged;

        // Said aloud, as what arrived while it opened is news to whoever listens.
        OnCommentsChanged();

        ViewerTimeZone = await WorkbenchTimes.ViewerTimeZone(jsRuntime, CancellationToken.None) ?? ViewerTimeZone;
    }

    public IEnumerable<WorkbenchReviewThread> ThreadsOf(string pageKey) => Threads.Where(t => t.PageKey == pageKey);

    public WorkbenchPageReview? PageOf(string pageKey) => Pages.GetValueOrDefault(pageKey);

    /// <summary>Whether this circuit can answer or finish a comment: any of them where comments go into the document, and from elsewhere only its own.</summary>
    public bool CanChange(string threadId) => SavesComments || IsKeptHere(threadId);

    /// <summary>Whether this circuit can delete a comment: on this machine any of them, and from elsewhere only one it keeps itself.</summary>
    public bool CanDelete(string threadId) => Access.IsLocal || IsKeptHere(threadId);

    private bool IsKeptHere(string threadId) => visitorComments.GetMap("threads").GetMap(threadId) is not null;

    /// <summary>Adds a comment, with the view's page state when it goes into the document; returns its id, or null when it has no text or the document isn't open.</summary>
    public async Task<string?> AddThread(string pageKey, string query, WorkbenchReviewAnchor anchor, string author, string text, string? state)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var id = Guid.NewGuid().ToString("N")[..16];

        if (SavesComments is false)
        {
            if (state is not null)
            {
                visitorStates[id] = state;
            }

            visitorComments.Transact(_ => WorkbenchReviewDocument.AddThread(visitorComments.GetMap("threads"), id, pageKey, query, anchor, author, text, state is not null));
            OnCommentsChanged();

            return id;
        }

        if (document is null)
            return null;

        var hasState = await attachments.SaveState(id, state);

        document.Transact(_ => WorkbenchReviewDocument.AddThread(document.GetMap("threads"), id, pageKey, query, anchor, author, text, hasState, IsGuest), null);

        return id;
    }

    /// <summary>Adds a reply to a comment; false when it has no text, or when the comment or the right to answer it is gone.</summary>
    public bool Reply(string threadId, string author, string text)
    {
        var added = false;

        if (string.IsNullOrWhiteSpace(text) is false)
        {
            EditComments(threadId, threads => added = WorkbenchReviewDocument.AddMessage(threads, threadId, fromAgent: false, author, text, IsGuest));
        }

        return added;
    }

    public void SetStatus(string threadId, WorkbenchReviewStatus status)
    {
        EditComments(threadId, threads => WorkbenchReviewDocument.SetStatus(threads, threadId, status, fromAgent: false));
    }

    /// <summary>The page state kept with a comment.</summary>
    public async Task<string?> ReadState(string threadId) => visitorStates.TryGetValue(threadId, out var state) ? state : await attachments.ReadState(threadId);

    /// <summary>Deletes a comment and the page state saved with it.</summary>
    public void Delete(string threadId)
    {
        if (CanDelete(threadId) is false)
            return;

        EditComments(threadId, threads => threads.Delete(threadId));
        visitorStates.Remove(threadId);

        if (SavesComments)
        {
            attachments.DeleteState(threadId);
        }
    }

    /// <summary>Edits a comment where it lives, when this circuit may change it.</summary>
    private void EditComments(string threadId, Action<BcrdtMap> edit)
    {
        if (SavesComments)
        {
            document?.Transact(_ => edit(document.GetMap("threads")), null);
        }
        else if (CanChange(threadId))
        {
            visitorComments.Transact(_ => edit(visitorComments.GetMap("threads")));
            OnCommentsChanged();
        }
    }

    public void SetPageStatus(string pageKey, WorkbenchPageStatus status, string by)
    {
        if (CanWrite is false)
            return;

        document?.Transact(_ => WorkbenchReviewDocument.SetPageStatus(document.GetMap("pages"), pageKey, status, by), null);
    }

    private void OnDocumentChanged(BcrdtUpdateEventArgs args) => OnCommentsChanged();

    private void OnAgentsChanged()
    {
        WatchAgent();
        Changed?.Invoke();
    }

    // Also when the document never opened, as a visitor's comments don't need it.
    private void OnCommentsChanged()
    {
        Refresh();
        Changed?.Invoke();
    }

    /// <summary>Reads the document into the properties above.</summary>
    private void Refresh()
    {
        List<WorkbenchReviewThread> saved = document is null ? [] : WorkbenchReviewDocument.ReadThreads(document.GetMap("threads"));

        // A visitor's comments are numbered on from the page's saved ones.
        Threads = [.. saved, .. WorkbenchReviewDocument.ReadThreads(visitorComments.GetMap("threads")).Select(t => t with { Number = t.Number + saved.Count(s => s.PageKey == t.PageKey) })];

        if (document is null)
            return;

        Pages = WorkbenchReviewDocument.ReadPages(document.GetMap("pages"));

        RefreshTasks();
        RefreshShare();
        WatchAgent();
    }

    /// <summary>
    /// An agent that stops calling changes nothing in the document, so the review and the Share button are told once the
    /// next of the agents, on the review or on a task, counts as gone.
    /// </summary>
    private void WatchAgent()
    {
        var now = DateTimeOffset.UtcNow;
        var nextGone = Tasks.Where(task => task.IsFinished is false).Select(task => task.SeenAt)
                            .OfType<DateTimeOffset>()
                            .Concat(presence.Agents.Select(agent => agent.At))
                            .Select(seen => seen + WorkbenchReviewAgentInfo.OnlineFor)
                            .Where(gone => gone > now)
                            .Select(gone => (DateTimeOffset?)gone)
                            .Min();

        if (nextGone is null)
            return;

        agentGoneTimer ??= new(_ =>
        {
            WatchAgent();
            Changed?.Invoke();
        });

        // The circuit can end while a callback that re-arms it is on its way.
        try
        {
            agentGoneTimer.Change(nextGone.Value + TimeSpan.FromSeconds(1) - now, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        visitorComments.Dispose();
        samples?.Dispose();

        if (document is null)
            return;

        document.Changed -= OnDocumentChanged;
        presence.Changed -= OnAgentsChanged;
        document.Sync?.Synced -= OnAgentsChanged;
        agentGoneTimer?.Dispose();
        await collaboration.CloseAsync(WorkbenchReviewDocument.Id);
    }
}
