//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Layout.Header;

public partial class Header : AppComponentBase
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }


    [AutoInject] private History history = default!;


    private string? firstUri;
    private string? pageTitle;
    private string? pageSubtitle;
    private bool showGoBackButton;
    private Action unsubscribePageTitleChanged = default!;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        firstUri = NavigationManager.Uri;

        unsubscribePageTitleChanged = PubSubService.Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async payload =>
        {
            (pageTitle, pageSubtitle, showGoBackButton) = ((string?, string?, bool))payload!;

            StateHasChanged();
        });
    }


    //#if (module != "Sales")
    private void OpenNavPanel()
    {
        PubSubService.Publish(ClientAppMessages.OPEN_NAV_PANEL);
    }
    //#endif

    private async Task GoBack()
    {
        // The page the app was opened on, such as a product from a shared link, has no page of the app before it.
        if (NavigationManager.Uri == firstUri)
        {
            NavigationManager.NavigateTo(CultureInfoManager.GetCurrentCultureUrl(PageUrls.Home));
            return;
        }

        await history.GoBack();
    }


    protected override async ValueTask DisposeAsync(bool disposing)
    {
        unsubscribePageTitleChanged?.Invoke();

        await base.DisposeAsync(disposing);
    }
}
