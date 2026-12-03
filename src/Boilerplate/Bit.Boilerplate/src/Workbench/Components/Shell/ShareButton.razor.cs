namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// The header's Share button, on this computer only: it opens <see cref="ShareDialog"/>, where the user asks a connected
/// agent for a public link to the Workbench, and a dot on it says while a link is out there.
/// </summary>
public partial class ShareButton
{
    [AutoInject] private WorkbenchReviewSession session = default!;

    [Parameter] public BitSize? Size { get; set; }

    private WorkbenchShareLink? Link => session.ShareLink;

    private bool IsLive => Link is { Status: WorkbenchShareStatus.Ready };

    private bool CanOpen => session.IsAgentConnected || Link is not null;

    private string ButtonHint => IsLive ? Localizer[nameof(WorkbenchStrings.ShareSharedWith), Link!.AllowedMailText]
                               : CanOpen ? Localizer[nameof(WorkbenchStrings.ShareTitle)]
                               : Localizer[nameof(WorkbenchStrings.ShareNeedsAgent)];

    protected override void OnInitialized()
    {
        session.Changed += OnSessionChanged;
    }

    private void OnSessionChanged() => InvokeAsync(StateHasChanged);

    public override async ValueTask DisposeAsync()
    {
        session.Changed -= OnSessionChanged;

        await base.DisposeAsync();
    }
}
