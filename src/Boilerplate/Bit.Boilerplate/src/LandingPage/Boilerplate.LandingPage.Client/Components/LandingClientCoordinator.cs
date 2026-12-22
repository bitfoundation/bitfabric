// [mirror] a device too slow for WebAssembly stays on Blazor Server - keep in sync with:
// - src/Client/Boilerplate.Client.Core/Components/AppClientCoordinator.cs (KeepSlowDevicesOnBlazorServer)
using Bit.Butil;

namespace Boilerplate.LandingPage.Client.Components;

/// <summary>
/// Measures, once a visit, how long the page's scripts kept the browser busy while it started, and marks a device too slow
/// to boot Blazor WebAssembly quickly, which landing.js then keeps on Blazor Server under Blazor Auto. Routes renders it.
/// </summary>
public partial class LandingClientCoordinator : LandingComponentBase
{
    [AutoInject] private Performance performance = default!;
    [AutoInject] private LocalStorage localStorage = default!;
    [AutoInject] private ILogger<LandingClientCoordinator> logger = default!;

    /// <summary>
    /// Set on a device too slow to boot Blazor WebAssembly quickly. landing.js reads it before Blazor Auto picks where a visit runs.
    /// </summary>
    public const string StayOnBlazorServerKey = "stay-on-blazor-server";

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // Waits for the page's first paint: these JavaScript calls resolve at once, so awaited here they'd run in the first render's browser task
            await Task.Delay(1);

            await KeepSlowDevicesOnBlazorServer();
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private async Task KeepSlowDevicesOnBlazorServer()
    {
        try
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
        catch (Exception exp)
        {
            // Storage turned off, or a circuit gone mid-call: the visit goes on, and the next one measures again
            LogMeasureFailed(logger, exp);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The page couldn't tell whether this device is too slow for WebAssembly")]
    private static partial void LogMeasureFailed(ILogger logger, Exception exception);
}
