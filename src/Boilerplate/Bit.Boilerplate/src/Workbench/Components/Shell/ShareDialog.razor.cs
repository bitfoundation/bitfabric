using Microsoft.AspNetCore.WebUtilities;
using QRCoder;

namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// The dialog <see cref="ShareButton"/> opens, on this computer only: it asks a connected agent for a public link to the
/// Workbench, open only to the email addresses the user names, then shows the link to the page the user is on with its QR
/// code. It sits in the Workbench layout, outside the header that would clip it, and opens again by itself in the circuit
/// that asked for the link once it is ready; <see cref="ShareNotifier"/> announces its arrival.
/// </summary>
public partial class ShareDialog
{
    // How long a request or a stop waits for an agent before the dialog says what to do.
    private static readonly TimeSpan slowAfter = TimeSpan.FromSeconds(30);
    // Making a link takes longer than taking the request.
    private static readonly TimeSpan makingIsSlowAfter = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan checkEvery = TimeSpan.FromSeconds(5);

    private const string ViewOnly = "view";
    private const string ViewAndComment = "comment";

    private bool isCopied;
    private bool isWatching;
    private string? access = ViewOnly;
    private string? mail;
    private (string Link, string Image)? qrCode;
    private Timer? slowTimer;

    [AutoInject] private WorkbenchReviewSession session = default!;
    [AutoInject] private Bit.Butil.Notification notification = default!;
    [AutoInject] private Bit.Butil.ServiceWorker serviceWorker = default!;
    [AutoInject] private Bit.Butil.WebAudio webAudio = default!;
    [AutoInject] private Bit.Butil.Clipboard clipboard = default!;

    private WorkbenchShareLink? Link => session.ShareLink;

    private BitChoiceGroupItem<string>[] AccessItems =>
    [
        new() { Value = ViewOnly, Text = Localizer[nameof(WorkbenchStrings.ShareViewOnly)] },
        new() { Value = ViewAndComment, Text = Localizer[nameof(WorkbenchStrings.ShareViewAndComment)] }
    ];

    // What the user wrote, or the addresses they shared with last time.
    private string? Mail => mail ?? WorkbenchStore.ShareMail;

    private IReadOnlyList<string>? AllowedMail => WorkbenchShareDocument.ParseAllowedMail(Mail);

    private string? MailError => string.IsNullOrWhiteSpace(Mail) || AllowedMail is not null
        ? null
        : Localizer[nameof(WorkbenchStrings.ShareWhoInvalid)].Value;

    private bool CanMake => session.IsAgentConnected && AllowedMail is not null;

    private bool IsTakingLong => Link switch
    {
        { Status: WorkbenchShareStatus.Requested } link => DateTimeOffset.UtcNow - link.RequestedAt > slowAfter,
        { Status: WorkbenchShareStatus.Preparing } link => DateTimeOffset.UtcNow - link.At > makingIsSlowAfter,
        { Status: WorkbenchShareStatus.Stopping } link => DateTimeOffset.UtcNow - link.At > slowAfter,
        _ => false
    };

    /// <summary>
    /// Whether the link is to the Progress page. Only an invited browser sees the agents' tasks, so that link always carries
    /// the invite, and the dialog says what it lets people do instead of offering View only, which would show them no task.
    /// </summary>
    private bool IsOnProgress => $"{new Uri(NavigationManager.Uri).AbsolutePath}/".StartsWith($"{WorkbenchUrls.Progress}/", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the link carries the invite key: its people can comment, and see and answer the agents' tasks.</summary>
    private bool Invites => IsOnProgress || access is ViewAndComment;

    /// <summary>The agent's link to the page the user is on, with the invite key when it invites.</summary>
    private string ShownLink
    {
        get
        {
            var link = $"{Link!.Url!.TrimEnd('/')}/{NavigationManager.ToBaseRelativePath(NavigationManager.Uri)}";

            return Invites ? QueryHelpers.AddQueryString(link, WorkbenchReviewers.QueryName, WorkbenchReviewers.Key) : link;
        }
    }

    protected override void OnInitialized()
    {
        session.Changed += OnSessionChanged;
    }

    /// <summary>The QR code of the link as a PNG, made again only when the link changes.</summary>
    private string QrCodeOf(string link)
    {
        if (qrCode is not { } made || made.Link != link)
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M);

            made = (link, $"data:image/png;base64,{Convert.ToBase64String(new PngByteQRCode(data).GetGraphic(8))}");
            qrCode = made;
        }

        return made.Image;
    }

    /// <summary>Asks the agent for the link, remembers who may open it, and asks the browser once to allow the notification of its arrival.</summary>
    private async Task Make()
    {
        if (CanMake is false || AllowedMail is not { } allowed)
            return;

        if (session.RequestShare(NavigationManager.BaseUri.TrimEnd('/'), allowed, WorkbenchStore.ReviewerName ?? Localizer[nameof(WorkbenchStrings.Reviewer)]) is false)
            return;

        WorkbenchStore.RememberShareMail(string.Join(", ", allowed));
        mail = null;
        WatchTheWait();

        await UnlockAudio();
        await AskToNotify();
    }

    private void Stop()
    {
        session.StopShare();
        WatchTheWait();
    }

    /// <summary>
    /// Renders again every little while the link waits for an agent, so the dialog says when it waits too long, or no longer;
    /// also for a link that already waited when this window opened.
    /// </summary>
    private void WatchTheWait()
    {
        var waits = Link is { Status: WorkbenchShareStatus.Requested or WorkbenchShareStatus.Preparing or WorkbenchShareStatus.Stopping };

        if (waits == isWatching)
            return;

        isWatching = waits;
        slowTimer ??= new(_ => InvokeAsync(StateHasChanged));
        slowTimer.Change(waits ? checkEvery : Timeout.InfiniteTimeSpan, waits ? checkEvery : Timeout.InfiniteTimeSpan);
    }

    private void Forget() => session.ForgetShare();

    private async Task Copy()
    {
        // A browser can refuse the clipboard to a copy that arrives after a server round trip; Safari always does.
        try
        {
            await clipboard.WriteText(ShownLink);
        }
        catch (JSException)
        {
            SnackBarService.Error(Localizer[nameof(WorkbenchStrings.CopyFailed)]);
            return;
        }

        isCopied = true;
        StateHasChanged();

        await Task.Delay(1500);

        isCopied = false;
        StateHasChanged();
    }

    /// <summary>Unlocks audio for the tone of the link's arrival, which browsers allow only after a click.</summary>
    private async Task UnlockAudio()
    {
        try
        {
            await webAudio.Resume();
        }
        catch (JSException)
        {
        }
    }

    /// <summary>Asks the browser to allow notifications, unless it was asked before, and registers the worker that opens a notification's page.</summary>
    private async Task AskToNotify()
    {
        try
        {
            var permission = await notification.GetPermission();

            if (permission is Bit.Butil.NotificationPermission.Default)
            {
                permission = await notification.RequestPermission();
            }

            if (permission is Bit.Butil.NotificationPermission.Granted)
            {
                await serviceWorker.Register("/workbench-sw.js");
            }
        }
        catch (JSException)
        {
        }
    }

    private void OnSessionChanged() => InvokeAsync(() =>
    {
        WatchTheWait();
        StateHasChanged();
    });

    public override async ValueTask DisposeAsync()
    {
        session.Changed -= OnSessionChanged;
        slowTimer?.Dispose();

        await base.DisposeAsync();
    }
}
