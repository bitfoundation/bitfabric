using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// The Review tab: the page's status, whether an agent hears this page, the composer for a pinned comment and the page's
/// threads. Comments can always be written; the page's status and the notifications need dev mode on this machine.
/// </summary>
public partial class ReviewPanel
{
    private bool showDone;
    private bool isSending;
    private NotifyToggle? notifyToggle;
    // The thread whose Delete was pressed and now asks for sure.
    private string? confirmingDeleteId;
    // The selected thread the list last followed, and whether it was done then.
    private (string Id, bool IsDone)? followedThread;

    [AutoInject] private WorkbenchReviewSession session = default!;
    [AutoInject] private WorkbenchDraftStore draftStore = default!;
    [AutoInject] private Bit.Butil.WebAudio webAudio = default!;

    [Parameter] public WorkbenchPageInfo Page { get; set; } = default!;

    /// <summary>Whether the review document couldn't be opened, which the panel says instead of listing no comments.</summary>
    [Parameter] public bool IsOpenFailed { get; set; }

    /// <summary>The spot a new comment is being written for; while it is set, the composer shows.</summary>
    [Parameter] public WorkbenchReviewAnchor? PendingAnchor { get; set; }

    [Parameter] public string? SelectedThreadId { get; set; }

    [Parameter] public EventCallback<WorkbenchReviewThread> OnSelect { get; set; }

    /// <summary>Opens the view a comment was left on, with the page state it had.</summary>
    [Parameter] public EventCallback<WorkbenchReviewThread> OnShow { get; set; }

    /// <summary>Saves the comment written; false when it couldn't be saved, and then its text stays in the field.</summary>
    [Parameter] public Func<string, Task<bool>>? OnSend { get; set; }

    [Parameter] public EventCallback OnCancel { get; set; }

    /// <summary>Starts picking a spot to comment on; the phone layout sets it, the desktop uses Comment mode instead.</summary>
    [Parameter] public EventCallback OnPin { get; set; }

    [Parameter] public string ReviewerName { get; set; } = string.Empty;

    [Parameter] public EventCallback<string?> ReviewerNameChanged { get; set; }

    private WorkbenchPageStatus PageStatus => session.PageOf(Page.Key)?.Status ?? WorkbenchPageStatus.Draft;

    private IEnumerable<WorkbenchReviewThread> PageThreads => session.ThreadsOf(Page.Key);

    private IEnumerable<WorkbenchReviewThread> VisibleThreads => PageThreads.Where(t => (t.Status is WorkbenchReviewStatus.Done) == showDone);

    private int OpenCount => PageThreads.Count(t => t.Status is not WorkbenchReviewStatus.Done);

    private int DoneCount => PageThreads.Count(t => t.Status is WorkbenchReviewStatus.Done);

    /// <summary>The agent that hears this page's comments, or null when none does, or when they never leave this tab.</summary>
    private WorkbenchReviewAgentInfo? Agent => session.ReachesAgents ? session.AgentOf(Page.Key) : null;

    private string AgentLine
    {
        get
        {
            if (Agent is not { } agent)
                return Localizer[session.CanWrite ? nameof(WorkbenchStrings.NoAgentListening) : nameof(WorkbenchStrings.AgentOffline)];

            if (session.Threads.FirstOrDefault(t => t.Id == agent.ThreadId && t.Status is WorkbenchReviewStatus.Working) is { } thread)
                return Localizer[nameof(WorkbenchStrings.AgentWorkingOn), agent.Name, thread.Number];

            return Localizer[nameof(WorkbenchStrings.AgentListening), agent.Name];
        }
    }

    /// <summary>Whether a comment waits for an answer that no agent is there to give.</summary>
    private bool IsWaitingForAgent(WorkbenchReviewThread thread)
    {
        return thread.Status is not WorkbenchReviewStatus.Done
            && thread.Messages.LastOrDefault() is { FromAgent: false }
            && session.CanChange(thread.Id)
            && Agent is null;
    }

    private string? CommentDraft => draftStore.TextOf(WorkbenchDraft.Comment(Page.Key));

    private void WriteComment(string? text) => draftStore.Write(WorkbenchDraft.Comment(Page.Key), text);

    private string? ReplyDraft(WorkbenchReviewThread thread) => draftStore.TextOf(WorkbenchDraft.Reply(thread.Id));

    private void WriteReply(WorkbenchReviewThread thread, string? text) => draftStore.Write(WorkbenchDraft.Reply(thread.Id), text);

    protected override void OnInitialized()
    {
        session.Changed += OnSessionChanged;
    }

    protected override void OnParametersSet()
    {
        // The list goes where the selected thread is listed when it gets selected or moves; other than that, it's the reviewer's to pick.
        (string Id, bool IsDone)? thread = PageThreads.FirstOrDefault(t => t.Id == SelectedThreadId) is { } selected ? (selected.Id, selected.Status is WorkbenchReviewStatus.Done) : null;

        if (thread is { } moved && moved != followedThread)
        {
            showDone = moved.IsDone;
        }

        followedThread = thread;
    }

    /// <summary>Names a comment's spot by its text; one without text by its component, or as "this spot" when neither is known.</summary>
    private string DescribeAnchor(WorkbenchReviewAnchor anchor) => anchor.Title ?? Localizer[nameof(WorkbenchStrings.ThisSpot)];

    /// <summary>The way a text of a comment reads: a Persian one from the right, also when it starts with a name in Latin letters.</summary>
    private static string DirectionOf(string text) => WorkbenchTextDirection.Of(text, WorkbenchTextDirection.LeftToRight);

    /// <summary>A short line naming the view a comment was left on: its device, theme, language and data state.</summary>
    private string DescribeView(WorkbenchScenario scenario)
    {
        var device = scenario.DevicePreset;
        var parts = new List<string> { WorkbenchTextDirection.Isolate(device.Key == DevicePresets.CustomKey ? FormattableString.Invariant($"{device.Width}×{device.Height}") : PreviewPane.GetDeviceName(device, Localizer)) };

        if (scenario.Theme is not WorkbenchThemeMode.System) parts.Add(Localizer[$"Theme{scenario.Theme}"]);
        if (scenario.Culture is not null) parts.Add(scenario.Culture);
        if (scenario.Data is not WorkbenchDataState.Live) parts.Add(Localizer[$"Data{scenario.Data}"]);

        return string.Join(" · ", parts);
    }

    private Task Select(WorkbenchReviewThread thread)
    {
        confirmingDeleteId = null;

        return OnSelect.InvokeAsync(thread);
    }

    /// <summary>
    /// Sends the comment written, which stays in the field with a message when it couldn't be saved; the click also unlocks
    /// audio for the reply tone, and may turn notifications on.
    /// </summary>
    private async Task Send()
    {
        if (CommentDraft is not { } text || string.IsNullOrWhiteSpace(text) || isSending)
            return;

        isSending = true;

        try
        {
            await UnlockAudio();

            if (OnSend is null || await OnSend(text) is false)
            {
                SnackBarService.Error(Localizer[nameof(WorkbenchStrings.CommentNotSaved)]);
                return;
            }

            showDone = false;
        }
        finally
        {
            isSending = false;
        }

        await OfferToNotify();
    }

    /// <summary>Unlocks audio for the reply tone, which browsers allow only after a click; a failure doesn't stop the click's work.</summary>
    private async Task UnlockAudio()
    {
        try
        {
            await webAudio.Resume();
        }
        catch (JSException)
        {
        }
    }

    private Task OfferToNotify() => notifyToggle?.Offer() ?? Task.CompletedTask;

    private Task CancelPending() => OnCancel.InvokeAsync();

    private void Reload() => NavigationManager.Refresh(forceReload: true);

    /// <summary>Ctrl+Enter, or Cmd+Enter on a Mac, sends the comment.</summary>
    private Task SendOnCtrlEnter(KeyboardEventArgs e) => IsSendKey(e) ? Send() : Task.CompletedTask;

    /// <summary>Ctrl+Enter, or Cmd+Enter on a Mac, sends the reply.</summary>
    private Task ReplyOnCtrlEnter(KeyboardEventArgs e, WorkbenchReviewThread thread) => IsSendKey(e) ? Reply(thread) : Task.CompletedTask;

    private static bool IsSendKey(KeyboardEventArgs e) => e.Key is "Enter" && (e.CtrlKey || e.MetaKey);

    private async Task Reply(WorkbenchReviewThread thread)
    {
        if (ReplyDraft(thread) is not { } text || string.IsNullOrWhiteSpace(text))
            return;

        if (session.Reply(thread.Id, ReviewerName, text) is false)
        {
            SnackBarService.Error(Localizer[nameof(WorkbenchStrings.CommentNotSaved)]);
            return;
        }

        // Out of the field before anything is awaited, so a second press sends nothing more.
        draftStore.Forget(WorkbenchDraft.Reply(thread.Id));

        await UnlockAudio();
        await OfferToNotify();
    }

    private void Delete(WorkbenchReviewThread thread)
    {
        confirmingDeleteId = null;
        session.Delete(thread.Id);
    }

    private void OnSessionChanged() => InvokeAsync(StateHasChanged);

    public override async ValueTask DisposeAsync()
    {
        session.Changed -= OnSessionChanged;

        await base.DisposeAsync();
    }
}
