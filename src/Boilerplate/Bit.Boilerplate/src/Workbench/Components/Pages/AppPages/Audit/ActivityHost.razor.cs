namespace Boilerplate.Workbench.Components.Pages.AppPages.Audit;

/// <summary>Hosts the app's Your activity on the activity log's sample rows (See WorkbenchAuditController), as wide as the settings page shows it (40rem).</summary>
public partial class ActivityHost
{
    private bool isReady;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (IsPrerendering)
            return;

        await WhenStateRestored();

        isReady = true;
    }
}
