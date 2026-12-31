using Bit.Bsync;
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>
/// A to-do item's photo, read from this device. One another device added is downloaded the first time it's shown, and stays
/// on the device from then on.
/// </summary>
public partial class OfflineTodoPhoto
{
    [AutoInject] private ObjectUrls objectUrls = default!;

    private string? url;
    private bool isLoading;
    private bool isTried;

    [Parameter, EditorRequired] public OfflineAccount Account { get; set; } = default!;

    [Parameter, EditorRequired] public BsyncBlobReference Photo { get; set; } = default!;

    [Parameter] public bool IsOffline { get; set; }

    [Parameter] public EventCallback<(string Url, string FileName)> OnOpen { get; set; }

    [Parameter] public EventCallback OnRemove { get; set; }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // The list renders after every sync, so a download that failed is tried again then.
        if (url is null && isLoading is false && (isTried is false || IsOffline is false))
        {
            await Load();
        }
    }

    private async Task Download()
    {
        await Load();

        if (url is null)
        {
            SnackBarService.Info(Localizer[nameof(AppStrings.OfflineTodoPhotoNotDownloaded)]); // A finger never sees the button's title.
        }
    }

    private async Task Load()
    {
        isTried = true;
        isLoading = true;

        try
        {
            if (await Account.ReadFile(Photo, CurrentCancellationToken) is { } content)
            {
                url = await objectUrls.Create(content, Photo.ContentType, track: false);
            }
        }
        finally
        {
            isLoading = false;
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        try
        {
            if (url is not null)
            {
                await objectUrls.Revoke(url);
            }
        }
        catch (JSDisconnectedException) { }

        await base.DisposeAsync(disposing);
    }
}
