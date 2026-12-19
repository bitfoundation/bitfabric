// [mirror] the top of every page - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Components/Layout/Header/LandingHeader.razor.cs
namespace Bit.Fabric.Client.Core.Components.Layout.Header;

/// <summary>
/// The top of every page but the identity pages: the top bar (AppTopBar) with the account menu, then the page's title, with
/// a way back where the page asks for one.
/// </summary>
public partial class Header : AppComponentBase
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [Parameter] public AppMenuSection[] Sections { get; set; } = [];


    [AutoInject] private History history = default!;
    [AutoInject] private ClientCoreSettings clientCoreSettings = default!;
    [AutoInject] private SignInModalService signInModalService = default!;


    private string? pageTitle;
    private string? pageSubtitle;
    private bool showGoBackButton;
    private bool isSignedIn;
    private Action unsubscribePageTitleChanged = default!;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        unsubscribePageTitleChanged = PubSubService.Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async payload =>
        {
            (pageTitle, pageSubtitle, showGoBackButton) = ((string?, string?, bool))payload!;

            StateHasChanged();
        });
    }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        isSignedIn = (await AuthenticationStateTask).User.IsAuthenticated();
    }


    /// <summary>One sign in, in a popup that keeps the visitor on the page; /sign-in stays for links and redirects.</summary>
    private async Task SignIn()
    {
        await signInModalService.SignIn();
    }

    private async Task GoBack()
    {
        await history.GoBack();
    }


    protected override async ValueTask DisposeAsync(bool disposing)
    {
        unsubscribePageTitleChanged?.Invoke();

        await base.DisposeAsync(disposing);
    }
}
