namespace Boilerplate.Workbench.Components.Shell;

/// <summary>Mutes or unmutes the Workbench's sounds: for the agents' replies, for what waits for the user and for a task that ends.</summary>
public partial class SoundToggle
{
    [AutoInject] private WorkbenchStore store = default!;
    [AutoInject] private WorkbenchReviewSession reviewSession = default!;

    [Parameter] public BitSize? Size { get; set; }

    protected override async Task OnInitializedAsync()
    {
        Subscribe(store);

        // The button first renders before the saved state is back, so it shows it once it is.
        await WhenStateRestored();
    }

    /// <summary>Waits for the saved state, as a change made before it is back is not saved.</summary>
    private async Task Toggle()
    {
        await WhenStateRestored();

        store.ToggleReplySound();
    }
}
