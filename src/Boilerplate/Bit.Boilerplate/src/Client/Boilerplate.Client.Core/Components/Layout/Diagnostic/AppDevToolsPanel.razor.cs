//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Layout.Diagnostic;

/// <summary>
/// The app's tab in bit BevTools (<see cref="AppBevTools.AppPanelId"/>). A plain component of the app that names no
/// Bit.BevTools type, so it may be public here while Bit.BevTools.wasm is lazily loaded (See <see cref="AppBevTools"/>).
/// </summary>
public partial class AppDevToolsPanel
{
    [AutoInject] private IAppUpdateService appUpdateService = default!;
    [AutoInject] private ClearAppFilesService clearAppFilesService = default!;

    // The first click throws the unexpected error, which every error tracker gets: the apps keep only a share of the
    // known ones, as the server does (See AppBelemetryProcessor).
    private static bool throwKnownException = true;

    private static async Task ThrowTestException()
    {
        await Task.Delay(250);

        throwKnownException = !throwKnownException;

        throw throwKnownException
            ? new DomainLogicException("Something bad happened.").WithData("TestData", 2)
            : new InvalidOperationException("Something critical happened.").WithData("TestData", 1);
    }

    private async Task ClearAppFiles()
    {
        //#if (offlineDb == true)
        if (await JSRuntime.InvokeAsync<bool>("confirm", "Changes made offline that the server doesn't have yet will be lost. Clear the app's files?") is false) return;

        //#endif
        await clearAppFilesService.ClearAppFiles(CurrentCancellationToken);
    }

    private async Task UpdateApp()
    {
        await appUpdateService.ForceUpdate();
    }
}
