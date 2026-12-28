using Bit.Belemetry;

namespace Boilerplate.LandingPage.Client.Components.Common;

public partial class ConsentBanner : IDisposable
{
    [AutoInject] private IBelemetryConsent consent = default!;
    [AutoInject] private LandingConsentPrompt prompt = default!;

    [Parameter] public string? SitePath { get; set; }

    private bool isVisible;
    private bool isChoosing;
    private bool analytics = true;
    private bool shouldFocus;
    private ElementReference title;
    private ElementReference? opener;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            prompt.Requested += Open;

            await consent.RefreshAsync();

            if (consent.IsDecided is false)
            {
                isVisible = true;
                StateHasChanged();
            }
        }

        if (shouldFocus)
        {
            shouldFocus = false;
            await title.FocusAsync();
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private void Open(ElementReference opener)
    {
        this.opener = opener;
        analytics = consent.IsGranted(BelemetryFeatures.PageViews);
        isChoosing = true;
        isVisible = true;
        shouldFocus = true;
        InvokeAsync(StateHasChanged);
    }

    private async Task OnKeyDown(KeyboardEventArgs args)
    {
        if (isChoosing && args.Key is "Escape")
        {
            await Close();
        }
    }

    // Leaves the answer as it was, and without one the question is asked again
    private async Task Close()
    {
        isChoosing = false;
        isVisible = consent.IsDecided is false;
        await GiveFocusBack();
    }

    private async Task GiveFocusBack()
    {
        if (opener is { } button)
        {
            opener = null;
            await button.FocusAsync();
        }
    }

    private Task Accept() => Decide(true);

    private Task Reject() => Decide(false);

    private Task Save() => Decide(analytics);

    private async Task Decide(bool analytics)
    {
        isVisible = false;
        isChoosing = false;

        await consent.SetAsync(LandingConsentPrompt.Always | (analytics ? LandingConsentPrompt.Analytics : BelemetryFeatures.None));
        await GiveFocusBack();
    }

    public void Dispose() => prompt.Requested -= Open;
}
