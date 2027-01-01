namespace Boilerplate.Client.Core.Components.Layout;

public partial class NavBar
{
    /// <summary>An instance's Classes add to its BitParams' rather than replace them, so the More list clears the bar's.</summary>
    private static readonly IBitComponentParams[] moreListParameters = [new BitNavBarParams { Classes = new() }];

    private bool isMoreOpen;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        NavigationManager.LocationChanged += NavigationManager_LocationChanged;
    }

    private void NavigationManager_LocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (isMoreOpen is false) return;

        isMoreOpen = false; // The device's back button changes the page, and More would stay over the next one.
        StateHasChanged();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (disposing)
        {
            NavigationManager.LocationChanged -= NavigationManager_LocationChanged;
        }

        await base.DisposeAsync(disposing);
    }

    /// <summary>
    /// The page under the current culture, which an option links to so a search engine that follows it meets no redirect
    /// (See <see cref="CultureInfoManager.GetCurrentCultureUrl"/>).
    /// </summary>
    private static string UrlOf(string url) => CultureInfoManager.GetCurrentCultureUrl(url);

    /// <summary>
    /// Every address of a page: the culture-less one the app's own code navigates to, and the page under each culture,
    /// so the option is marked whichever the page was opened by.
    /// </summary>
    private static string[] AddressesOf(string url) => [url, .. CultureInfoManager.GetCultureUrls(url)];
}
