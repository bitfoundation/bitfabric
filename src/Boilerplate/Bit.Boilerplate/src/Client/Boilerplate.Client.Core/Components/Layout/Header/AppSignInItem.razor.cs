namespace Boilerplate.Client.Core.Components.Layout.Header;

/// <summary>
/// The sign-in and sign-up items of the account menu, the nav panel and the Sales top bar's sheet. The parent opens the dialog
/// (SignInModalService) on OnClick, after closing its own menu, and the links lead back to the page shown.
/// </summary>
public partial class AppSignInItem
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [Parameter, EditorRequired] public EventCallback OnClick { get; set; }

    /// <summary>Only the dialog's button and Sign up, as icons, for the collapsed nav panel.</summary>
    [Parameter] public bool IconOnly { get; set; }


    private string UrlOf(string page) => $"{CultureInfoManager.GetCurrentCultureUrl(page)}?return-url={Uri.EscapeDataString(NavigationManager.GetRelativePath())}";


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        NavigationManager.LocationChanged += NavigationManager_LocationChanged;
    }

    private void NavigationManager_LocationChanged(object? sender, LocationChangedEventArgs e) => StateHasChanged();


    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (disposing)
        {
            NavigationManager.LocationChanged -= NavigationManager_LocationChanged;
        }

        await base.DisposeAsync(disposing);
    }
}
