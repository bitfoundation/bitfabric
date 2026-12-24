using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>
/// Shows <see cref="OfflineTodoList"/> once the app has what keeps the data on this device, which the web app downloads the
/// first time it's needed. A prerendered page shows no item: the server has no device to read them from.
/// </summary>
public partial class OfflineTodoPage
{
    [AutoInject] private OfflineDb offlineDb = default!;

    private bool isReady;
    private bool loadFailed;

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        await Load();
    }

    private async Task Load()
    {
        try
        {
            await offlineDb.LoadAssemblies();

            isReady = true;
            loadFailed = false;
        }
        catch (Exception exp)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }

        StateHasChanged();
    }
}
