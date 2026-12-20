namespace Bit.Fabric.LandingPage.Client.Components;

// [mirror] the culture segment every page's address starts with - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Pages/AppPageBase.cs
public abstract partial class LandingPageBase : LandingComponentBase
{
    [Parameter] public string? culture { get; set; }

    /// <summary>
    /// Cascaded by Routes, so a page that serves several addresses, such as ComparePage, renders again as the visitor moves
    /// between them: a page whose parameters are all strings left as they were isn't rendered again.
    /// </summary>
    [CascadingParameter] public RouteData? RouteData { get; set; }

    /// <summary>The page's address without its query and trailing slash, which the head's canonical link names.</summary>
    protected string CanonicalUrl => LandingPageData.CanonicalOf(new Uri(NavigationManager.Uri));

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // A route's culture segment takes any word, so one that isn't a supported language makes the page a 404
        if (string.IsNullOrWhiteSpace(culture) is false && LandingCultures.IsPrefix(culture) is false)
        {
            NavigationManager.NotFound();
        }
    }
}
