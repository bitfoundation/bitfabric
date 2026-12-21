namespace Boilerplate.Workbench.Components.Preview;

/// <summary>
/// The app's consent banner over a view the Consent banner checkbox turns it on for, asking as on a first visit: what the view
/// answered before is forgotten each time it opens.
/// </summary>
public partial class PreviewConsentBanner
{
    [AutoInject] private IStorageService storageService = default!;

    private bool isReady;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (IsPrerendering)
            return;

        // The answer is kept with the view (See WorkbenchViewStorage), so it's restored before it's forgotten.
        await WhenStateRestored();
        await storageService.RemoveItem(ConsentService.StorageKey);

        isReady = true;
    }
}
