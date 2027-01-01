namespace Bit.Fabric.LandingPage.Client.Components.Pages;

public partial class OpenSourceLicensesPage
{
    /// <summary>
    /// The acknowledgements are some 85 cards, and rendered with the rest of the page they took a large part of its start on a
    /// phone (bitfabric-internal/specs/app-shell.md). On WebAssembly they follow once the page's frame has shown; a page
    /// rendered on the server has them at once, as they are the license notice and a visitor already sees them.
    /// </summary>
    private bool showAcknowledgements;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (OperatingSystem.IsBrowser() is false)
        {
            showAcknowledgements = true;
            return;
        }

        // The page as it is, then the acknowledgements in a render of their own, after the browser had its turn to paint.
        StateHasChanged();
        await Task.Delay(1);
        showAcknowledgements = true;
    }
}
