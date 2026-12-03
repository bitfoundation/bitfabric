namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// The header's Share button, on this computer only: it opens <see cref="ShareDialog"/>, where the user asks a connected
/// agent for a public link to the Workbench, and a dot on it says while a link is out there.
/// </summary>
public partial class ShareButton
{
    [AutoInject] private WorkbenchReviewSession session = default!;
    [AutoInject] private ILogger<ShareButton> logger = default!;

    [Parameter] public BitSize? Size { get; set; }

    private WorkbenchShareLink? Link => session.ShareLink;

    // Until the agent says its bit share stopped, the link still opens.
    private bool IsLive => Link is { Status: WorkbenchShareStatus.Ready or WorkbenchShareStatus.Stopping, Url: not null };

    private bool CanOpen => session.IsAgentConnected || Link is not null;

    private string ButtonHint => IsLive ? Localizer[nameof(WorkbenchStrings.ShareSharedWith), Link!.AllowedMailText]
                               : CanOpen ? Localizer[nameof(WorkbenchStrings.ShareTitle)]
                               : Localizer[nameof(WorkbenchStrings.ShareNeedsAgent)];

    protected override void OnInitialized()
    {
        session.Changed += OnSessionChanged;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender is false || session.IsOnThisMachine is false)
            return;

        // Whether an agent is connected is known once the review document is open, which opening it doesn't announce,
        // and the header's own render after it leaves this button as it was.
        try
        {
            await session.Open(Localizer[nameof(WorkbenchStrings.Reviewer)]);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The review document could not be opened for the Share button.");
            return;
        }

        if (CurrentCancellationToken.IsCancellationRequested is false)
        {
            StateHasChanged();
        }
    }

    private void OnSessionChanged() => InvokeAsync(StateHasChanged);

    public override async ValueTask DisposeAsync()
    {
        session.Changed -= OnSessionChanged;

        await base.DisposeAsync();
    }
}
