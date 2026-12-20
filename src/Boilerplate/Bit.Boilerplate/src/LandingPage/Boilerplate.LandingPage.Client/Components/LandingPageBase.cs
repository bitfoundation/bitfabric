namespace Boilerplate.LandingPage.Client.Components;

public partial class LandingPageBase : LandingComponentBase
{
    [Parameter] public string? Culture { get; set; }

    /// <summary>
    /// Cascaded by Routes, so a page that serves several addresses, such as a sample's legal pages, renders again as the
    /// visitor moves between them: a page whose parameters are all strings left as they were isn't rendered again.
    /// </summary>
    [CascadingParameter] public RouteData? RouteData { get; set; }

    protected override void OnParametersSet()
    {
        // A route's culture segment takes any word, so one that isn't a supported prefix makes the page a 404
        if (Culture is not null && LandingCultures.IsPrefix(Culture) is false)
        {
            NavigationManager.NotFound();
        }

        base.OnParametersSet();
    }
}
