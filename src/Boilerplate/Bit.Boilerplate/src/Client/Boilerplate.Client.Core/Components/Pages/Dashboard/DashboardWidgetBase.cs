//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

/// <summary>
/// A dashboard widget: it loads its data when it starts, shows placeholders only until that first load ends, and with SignalR
/// loads it again whenever the server says the dashboard's data changed.
/// </summary>
public abstract class DashboardWidgetBase<TData> : AppComponentBase
    where TData : class
{
    //#if (signalR == true)
    private Action? unsubscribe;
    //#endif

    /// <summary>Null until the first load ends.</summary>
    protected TData? Data { get; private set; }

    protected abstract Task<TData> Load(CancellationToken cancellationToken);

    /// <summary>Called after each load, to turn the data into what the widget draws, such as a chart's configuration.</summary>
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

    private async Task GetData()
    {
        var data = await Load(CurrentCancellationToken);

        OnDataLoaded(data);
        Data = data;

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
