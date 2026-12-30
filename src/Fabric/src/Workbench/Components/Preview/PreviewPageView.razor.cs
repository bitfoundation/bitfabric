using Bit.Fabric.Workbench.Components.Pages.HomeDirections;
using Bit.Fabric.Workbench.Components.Pages.Site;
using RouteData = Microsoft.AspNetCore.Components.RouteData;

namespace Bit.Fabric.Workbench.Components.Preview;

/// <summary>
/// Renders a catalog page the way the router would, so its [Authorize] rules decide between the page and the app's
/// not-authorized page for the scenario's user.
/// </summary>
public partial class PreviewPageView
{
    private RouteData routeData = default!;
    private PreviewErrorBoundary? errorBoundary;
    private bool isReady;

    /// <summary>The pages whose heroes hold their own h1, for which the app's header shows no title (bitfabric-internal/specs/home-page.md, 2026-11-18).</summary>
    private static readonly string[] heroPages =
    [
        SitePageHost.HomeKey, SitePageHost.FeaturesKey, SitePageHost.CostKey, SitePageHost.CliKey, SitePageHost.FeatureAuditKey,
        SitePageHost.PricingKey, SitePageHost.CompareKey, SitePageHost.ForKey, SitePageHost.TrustKey, SitePageHost.AboutKey,
        SitePageHost.ReleasesKey, SitePageHost.NotFoundKey, SitePageHost.ContentsKey, HomeDirectionsPage.Key
    ];

    [AutoInject] private BlexManager blexManager = default!;
    [AutoInject] private PubSubService pubSubService = default!;

    [Parameter] public WorkbenchPageInfo Page { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        // The app's pages load their data once interactive, and may read what the device keeps, which is the view's own
        // (See WorkbenchViewStorage), so they and the hosts that show them wait for it to be restored.
        if (Page.AppPageType is null)
        {
            isReady = true;
            return;
        }

        if (IsPrerendering)
            return;

        await WhenStateRestored();

        isReady = true;
    }

    protected override void OnParametersSet()
    {
        // A new RouteData only for another page, so a re-render doesn't recreate the page.
        if (routeData?.PageType != Page.ComponentType)
        {
            routeData = new(Page.ComponentType, new Dictionary<string, object?>(Page.RouteValues));

            // A page of the app gives the header its own title (See AppPageData), a design gets the catalog's.
            if (Page.AppPageType is null)
            {
                var title = heroPages.Contains(Page.Key) ? null : Localizer[Page.TitleKey].Value;
                pubSubService.Publish(ClientAppMessages.PAGE_DATA_CHANGED, (title, (string?)null, false), keepLatest: true);
            }
        }
    }

    /// <summary>A failed page still counts as settled, so the shell stops waiting for it and screenshots show the error.</summary>
    private async Task OnPageFailed()
    {
        // An exception thrown here would end the circuit, as the boundary rethrows what its handler throws.
        if (IsPrerendering)
            return;

        try
        {
            await JSRuntime.InvokeVoidAsync("workbench.markReady");
        }
        catch (Exception exception) when (exception is JSDisconnectedException or JSException or OperationCanceledException)
        {
        }
    }

    /// <summary>
    /// Puts the page's stores back to their defaults, removes what the browser saved for this view and renders it again.
    /// </summary>
    private async Task ResetView()
    {
        blexManager.ResetAll();
        await Persistor.ClearAsync();

        errorBoundary?.Recover();
    }
}
