namespace Boilerplate.LandingPage.Client.Components.Common;

public partial class StoreRating
{
    [AutoInject] private IStoreListingClient storeListingClient = default!;

    [Parameter, EditorRequired] public string? AppleAppId { get; set; }

    [Parameter] public string? Class { get; set; }

    [PersistentState] public StoreListing? Listing { get; set; }

    protected override async Task OnInitializedAsync()
    {
        if (AppleAppId is not null)
        {
            Listing ??= await storeListingClient.GetAppStoreListingAsync(AppleAppId, CancellationToken.None);
        }

        await base.OnInitializedAsync();
    }
}
