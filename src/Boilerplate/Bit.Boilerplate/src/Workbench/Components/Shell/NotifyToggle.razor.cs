namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// The switch for the browser's notifications of what an agent answers or asks, on the Review tab and the Progress page, for
/// the user on this machine in dev mode.
/// </summary>
public partial class NotifyToggle
{
    private bool isBlocked;
    // The switch shows on while the browser asks, so a refusal turns it back off.
    private bool isAsking;

    [AutoInject] private WorkbenchReviewSession session = default!;
    [AutoInject] private Bit.Butil.Notification notification = default!;
    [AutoInject] private Bit.Butil.ServiceWorker serviceWorker = default!;
    [AutoInject] private Bit.Butil.WebAudio webAudio = default!;

    protected override async Task OnInitializedAsync()
    {
        Subscribe(WorkbenchStore);

        // The switch first renders before the saved state is back, so it shows it once it is.
        await WhenStateRestored();
    }

    /// <summary>Offers notifications once, after the user first wrote something, unless the browser denied them.</summary>
    public async Task Offer()
    {
        if (session.CanWrite is false || WorkbenchStore.WasAskedToNotify || WorkbenchStore.ReplyNotifications)
            return;

        WorkbenchStore.MarkAskedToNotify();

        if (await notification.GetPermission() is Bit.Butil.NotificationPermission.Denied)
            return;

        await Set(true);
        StateHasChanged();
    }

    /// <summary>
    /// Turning on asks the browser's permission and registers the service worker that opens a notification's page;
    /// a refusal leaves notifications off and says so.
    /// </summary>
    private async Task Set(bool on)
    {
        isBlocked = false;
        isAsking = on;

        try
        {
            if (on)
            {
                await webAudio.Resume();

                isBlocked = await notification.RequestPermission() is not Bit.Butil.NotificationPermission.Granted;

                if (isBlocked is false)
                {
                    await serviceWorker.Register("/workbench-sw.js");
                }
            }

            WorkbenchStore.SetReplyNotifications(on && isBlocked is false);
        }
        finally
        {
            isAsking = false;
        }
    }
}
