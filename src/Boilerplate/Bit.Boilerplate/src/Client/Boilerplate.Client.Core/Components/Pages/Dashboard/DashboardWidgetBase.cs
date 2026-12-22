//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public abstract class DashboardWidgetBase<TData> : AppComponentBase
    where TData : class
{
    //#if (signalR == true)
    private Action? unsubscribe;
    //#endif

    /// <summary>Null until the first load ends.</summary>
    protected TData? Data { get; private set; }

    /// <summary>Whether there is nothing to show because the load failed; a failed refresh keeps what is shown.</summary>
    protected bool LoadFailed { get; private set; }

    protected abstract Task<TData> Load(CancellationToken cancellationToken);

    protected virtual void OnDataLoaded(TData data) { }

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        //#if (signalR == true)
        // Instead of reloading the whole app, refresh only this widget's data when the dashboard changes.
        unsubscribe = PubSubService.Subscribe(SharedAppMessages.DASHBOARD_DATA_CHANGED, async _ => await InvokeAsync(GetData));
        //#endif

        await GetData();
    }

    protected async Task GetData()
    {
        try
        {
            var data = await Load(CurrentCancellationToken);

            OnDataLoaded(data);
            Data = data;
            LoadFailed = false;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            LoadFailed = Data is null;
            ExceptionHandler.Handle(exp, LoadFailed ? ExceptionDisplayKind.None : ExceptionDisplayKind.Default);
        }

        StateHasChanged();
    }

    //#if (signalR == true)
    protected override async ValueTask DisposeAsync(bool disposing)
    {
        unsubscribe?.Invoke();

        await base.DisposeAsync(disposing);
    }
    //#endif
}
