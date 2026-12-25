//+:cnd:noEmit
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Boilerplate.Client.Core.Components.Layout.Diagnostic;

/// <summary>
/// Hosts bit BevTools, the app's in-app developer tools, and opens it on <see cref="ClientAppMessages.SHOW_DEV_TOOLS"/>:
/// published by tapping the header's spacer 7 times (DiagnosticSpacer), by the error boundary's button, and by
/// `App.showDevTools()` in the browser's console. Nothing of BevTools is downloaded or runs before the first of them.
/// The app's own panel in it is <see cref="AppDevToolsPanel"/>.
/// It stays from the start, since a failure during the start asks it to open (See AppErrorBoundary).
/// </summary>
public partial class AppDevTools
{
    [AutoInject] private IServiceProvider services = default!;
    [AutoInject] private LazyAssemblyLoader lazyAssemblyLoader = default!;
    //#if (signalR == true)
    [AutoInject] private ClearAppFilesService clearAppFilesService = default!;
    //#endif

    private readonly List<Action> unsubscribers = [];
    private bool isOpening;
    private RenderFragment? bevToolsPanel;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        unsubscribers.Add(PubSubService.Subscribe(ClientAppMessages.SHOW_DEV_TOOLS, async payload =>
        {
            await InvokeAsync(() => Open(payload as string));
        }));

        //#if (signalR == true)
        // Here rather than in AppClientCoordinator's handler of the chatbot's message, which answers the server before the
        // app reloads.
        unsubscribers.Add(PubSubService.Subscribe(ClientAppMessages.CLEAR_APP_FILES, async _ =>
        {
            await clearAppFilesService.ClearAppFiles(CurrentCancellationToken);
        }));
        //#endif
    }

    private async Task Open(string? panel)
    {
        // A second ask while the first still downloads BevTools.
        if (isOpening) return;

        isOpening = true;

        try
        {
            if (await IsAllowed() is false)
            {
                bevToolsPanel = null;
                SnackBarService.Error(Localizer[nameof(AppStrings.ForbiddenException)]);
                return;
            }

            if (AppPlatform.IsAot is false)
            {
                await lazyAssemblyLoader.LoadAssembliesAsync(["Bit.BevTools.wasm", "Bit.BevTools.Loader.wasm", "Bit.BevTools.Belemetry.wasm"]);
            }

            var (panelId, query) = ParsePanel(panel);
            AppBevTools.Open(services, panelId, query);
            bevToolsPanel = AppBevTools.Panel;
        }
        finally
        {
            isOpening = false;
            StateHasChanged();
        }
    }

    /// <summary>One process serves every user on Blazor Server, and BevTools shows them the server side objects of their circuit.</summary>
    private async Task<bool> IsAllowed()
    {
        return AppPlatform.IsBlazorHybridOrBrowser
            || AppEnvironment.IsDevelopment()
            || await AuthorizationService.IsAuthorized((await AuthenticationStateTask).User, AppFeatures.System.DevTools_Use);
    }

    /// <summary>
    /// The payload of <see cref="ClientAppMessages.SHOW_DEV_TOOLS"/>: a BevTools panel's id, optionally followed by a space
    /// and a filter for that panel (<c>logs level:error</c>). None opens the app's own panel.
    /// </summary>
    internal static (string PanelId, string? Query) ParsePanel(string? panel)
    {
        if (string.IsNullOrWhiteSpace(panel))
            return (AppBevTools.AppPanelId, null);

        var parts = panel.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return (parts[0], parts.Length > 1 ? parts[1] : null);
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        unsubscribers.ForEach(unsubscriber => unsubscriber());

        await base.DisposeAsync(disposing);
    }
}
