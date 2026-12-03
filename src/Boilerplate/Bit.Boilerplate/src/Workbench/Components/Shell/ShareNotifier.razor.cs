namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// Announces the Workbench's public link once an agent made it: the reply tone, unless the Workbench is muted, and a
/// notification where the browser allows them. It renders nothing and sits in the Workbench layout, so it works on every page.
/// </summary>
public partial class ShareNotifier
{
    // Only a link made after this circuit started is announced, so a reload doesn't ring for one made before.
    private readonly DateTimeOffset startedAt = DateTimeOffset.UtcNow;
    private readonly HashSet<string> announced = [];

    [AutoInject] private WorkbenchReviewSession session = default!;
    [AutoInject] private WorkbenchStore store = default!;
    [AutoInject] private Bit.Butil.Notification notification = default!;
    [AutoInject] private Bit.Butil.WebAudio webAudio = default!;

    protected override void OnInitialized()
    {
        session.Changed += OnSessionChanged;
    }

    private void OnSessionChanged() => InvokeAsync(Announce);

    private async Task Announce()
    {
        if (session.CanWrite is false || session.ShareLink is not { Status: WorkbenchShareStatus.Ready, Url: { } url } link || link.At <= startedAt || announced.Add(link.Id) is false)
            return;

        await TryAsync(async () =>
        {
            if (await notification.GetPermission() is not Bit.Butil.NotificationPermission.Granted)
                return;

            await notification.Show(Localizer[nameof(WorkbenchStrings.ShareReady)], new()
            {
                Body = url,
                Tag = $"workbench-share-{link.Id}",
                Icon = "/images/icons/bit-icon-512.png",
                Silent = store.IsReplySoundMuted,
                Data = $"/{NavigationManager.ToBaseRelativePath(NavigationManager.Uri)}"
            });
        });

        if (store.IsReplySoundMuted is false)
        {
            await TryAsync(async () => await webAudio.PlayTone(880, 180));
        }
    }

    /// <summary>Runs a browser call, ignoring the error it raises where the browser can't do it.</summary>
    private static async Task TryAsync(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (JSException)
        {
        }
    }

    public override async ValueTask DisposeAsync()
    {
        session.Changed -= OnSessionChanged;

        await base.DisposeAsync();
    }
}
