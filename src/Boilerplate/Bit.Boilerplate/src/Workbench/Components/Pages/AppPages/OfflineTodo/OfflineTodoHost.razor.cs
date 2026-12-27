using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;
using Boilerplate.Workbench.Components.Pages.AppPages.OfflineTodo.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.OfflineTodo;

/// <summary>
/// The app's offline to-do page on the app's own <see cref="OfflineDb"/>, which syncs with <see cref="WorkbenchSyncServer"/>.
/// The Sync switch first does what brings the page into its case: the device loses its connection, or changes something the
/// server doesn't simply take.
/// </summary>
public partial class OfflineTodoHost
{
    public const string PageKey = "offline-todo";
    public const string SyncSwitch = "sync";
    public const string Synced = "synced";
    public const string Offline = "offline";
    public const string NeedsDecision = "decision";

    [AutoInject] private OfflineDb offlineDb = default!;
    [AutoInject] private WorkbenchSyncServer syncServer = default!;

    private bool isReady;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        var chosenCase = WorkbenchPageCatalog.Find(PageKey)!.Switches.Single(s => s.Key == SyncSwitch).Resolve(Scenario).Value;

        if (chosenCase is not Synced)
        {
            if (IsPrerendering) return;

            await ScenarioState.Track(Prepare(chosenCase));
        }

        isReady = true;
    }

    /// <summary>Syncs first, so the device has the items, unless the view's data state keeps it from any.</summary>
    private async Task<bool> Prepare(string chosenCase)
    {
        var account = await offlineDb.Open(CurrentCancellationToken);
        await account.Sync(TimeSpan.FromSeconds(5), CurrentCancellationToken);

        if ((await account.GetTodoItems(CurrentCancellationToken)).Find(item => item.Title is WorkbenchSyncServer.RenamedItem) is not { } item) return false;

        if (chosenCase is Offline)
        {
            syncServer.IsOffline = true;
        }
        else
        {
            await syncServer.RenameOnAnotherDevice(item.Id);
            await account.TodoItems.SaveAsync(new() { Title = WorkbenchSyncServer.RefusedItem }, CurrentCancellationToken);
        }

        item.Title = "Email the Model Y buyer";
        await account.TodoItems.SaveAsync(item, CurrentCancellationToken);
        return true;
    }
}
