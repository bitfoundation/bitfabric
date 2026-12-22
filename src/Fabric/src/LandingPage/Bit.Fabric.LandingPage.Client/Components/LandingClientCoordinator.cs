// [mirror] a device too slow for WebAssembly stays on Blazor Server - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/AppClientCoordinator.cs (KeepSlowDevicesOnBlazorServer)
namespace Bit.Fabric.LandingPage.Client.Components;

/// <summary>
/// Measures, once a visit, how long the page's scripts kept the browser busy while it started, and marks a device too slow
/// to boot Blazor WebAssembly quickly, which landing.js then keeps on Blazor Server under Blazor Auto. Routes renders it.
/// </summary>
public partial class LandingClientCoordinator : LandingComponentBase
{
    [AutoInject] private Performance performance = default!;
    [AutoInject] private LocalStorage localStorage = default!;

    /// <summary>
    /// Set on a device too slow to boot Blazor WebAssembly quickly. landing.js reads it before Blazor Auto picks where a visit runs.
    /// </summary>
    public const string StayOnBlazorServerKey = "stay-on-blazor-server";

    protected override async Task OnInitAsync()
    {
        if (InPrerenderSession)
            return;

        // Waits for the page's first paint: these JavaScript calls resolve at once, so awaited here they'd run in the first render's browser task
        await Task.Delay(1);

        await KeepSlowDevicesOnBlazorServer();
    }

    private async Task KeepSlowDevicesOnBlazorServer()
    {
        var scriptMs = (await performance.GetLongAnimationFrames()).SelectMany(f => f.Scripts).Sum(s => s.Duration);

        // Blazor WebAssembly takes load off the server, but this device lacks the processing power to boot it quickly,
        // so it is better off staying on Blazor Server. A later visit that measures it fast enough lets it go back.
        if (scriptMs >= 50)
        {
            await localStorage.SetItem(StayOnBlazorServerKey, "true");
        }
        else
        {
            await localStorage.RemoveItem(StayOnBlazorServerKey);
        }
    }
}
