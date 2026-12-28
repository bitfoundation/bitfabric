using Bit.Butil;

namespace Boilerplate.LandingPage.Client.Components.Common;

public partial class ShareButtons
{
    [AutoInject] private Clipboard clipboard = default!;
    [AutoInject] private Navigator navigator = default!;

    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter, EditorRequired] public string Url { get; set; } = default!;

    [Parameter] public string? Class { get; set; }

    private bool canShare;
    private bool copied;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                canShare = await navigator.CanShare(new ShareData { Title = Title, Url = Url });
                StateHasChanged();
            }
            catch (JSException)
            {
                // Butil calls navigator.canShare even in a browser without it, such as Firefox on a desktop: no share button there.
            }
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private async Task Share()
    {
        try
        {
            await navigator.Share(new ShareData { Title = Title, Url = Url });
        }
        catch (JSException)
        {
            // The visitor closed the share sheet
        }
    }

    private async Task Copy()
    {
        try
        {
            await clipboard.WriteText(Url);
            copied = true;
        }
        catch (JSException)
        {
            // A browser may refuse the clipboard once the answer took a round trip to the server
        }
    }

    private static string Encoded(string value) => Uri.EscapeDataString(value);
}
