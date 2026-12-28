// [mirror] a device too slow for WebAssembly stays on Blazor Server - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/AppClientCoordinator.cs (KeepSlowDevicesOnBlazorServer)
namespace Bit.Fabric.LandingPage.Client.Components;

/// <summary>
/// Counts the pages a visitor reads, and measures, once a visit, how long the page's scripts kept the browser busy while it
/// started: it marks a device too slow to boot Blazor WebAssembly quickly, which landing.js then keeps on Blazor Server under
/// Blazor Auto. Routes renders it beside every page it finds.
/// </summary>
public partial class LandingClientCoordinator : LandingComponentBase
{
    [AutoInject] private Performance performance = default!;
    [AutoInject] private LocalStorage localStorage = default!;

    private string? countedPath;

    /// <summary>The page the router found, which every navigation hands over anew.</summary>
    [Parameter, EditorRequired] public RouteData RouteData { get; set; } = default!;

    /// <summary>
    /// Set on a device too slow to boot Blazor WebAssembly quickly. landing.js reads it before Blazor Auto picks where a visit runs.
    /// </summary>
    public const string StayOnBlazorServerKey = "stay-on-blazor-server";

    /// <summary>How many visits a marked device stays on Blazor Server before it tries WebAssembly again.</summary>
    private const int VisitsBeforeRetry = 10;

    protected override async Task OnInitAsync()
    {
        if (InPrerenderSession)
            return;

        // Waits for the page's first paint: these JavaScript calls resolve at once, so awaited here they'd run in the first render's browser task
        await Task.Delay(1);

        await JSRuntime.InvokeVoidAsync("landing.prefetchNextVisit");

        await KeepSlowDevicesOnBlazorServer();
    }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (InPrerenderSession)
            return;

        // The router also renders for a new query or hash of the page being read, such as an opened sheet's or a chapter's
        var path = new Uri(NavigationManager.Uri).AbsolutePath;

        // A link into another language reloads the page, which counts it then (See Routes.OnNavigateAsync)
        var (culture, page) = LandingCultures.Split(path);

        if (path == countedPath || culture.Name != CultureInfo.CurrentUICulture.Name)
            return;

        countedPath = path;
        LandingMetrics.PageViewed(RouteData.PageType, page);
    }

    private async Task KeepSlowDevicesOnBlazorServer()
    {
        var scriptMs = (await performance.GetLongAnimationFrames()).SelectMany(f => f.Scripts).Sum(s => s.Duration);

        // Blazor WebAssembly takes load off the server, but this device lacks the processing power to boot it quickly,
        // so it is better off staying on Blazor Server. On the server every device measures fast, so it takes a number of
        // visits there before it goes back, in case it was only busy that once.
        if (scriptMs >= 50)
        {
            await localStorage.SetItem(StayOnBlazorServerKey, VisitsBeforeRetry.ToString(CultureInfo.InvariantCulture));
        }
        else if (int.TryParse(await localStorage.GetItem(StayOnBlazorServerKey), CultureInfo.InvariantCulture, out var visitsLeft) && visitsLeft > 1)
        {
            await localStorage.SetItem(StayOnBlazorServerKey, (visitsLeft - 1).ToString(CultureInfo.InvariantCulture));
        }
        else
        {
            await localStorage.RemoveItem(StayOnBlazorServerKey);
        }
    }
}
