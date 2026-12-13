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

        await base.OnAfterRenderAsync(firstRender);
    }

    private void Open()
    {
        analytics = consent.IsGranted(BelemetryFeatures.PageViews);
        isChoosing = true;
        isVisible = true;
        InvokeAsync(StateHasChanged);
    }

    private Task Accept() => Decide(true);

    private Task Reject() => Decide(false);

    private Task Save() => Decide(analytics);

    private async Task Decide(bool analytics)
    {
        isVisible = false;
        isChoosing = false;

        await consent.SetAsync(LandingConsentPrompt.Always | (analytics ? LandingConsentPrompt.Analytics : BelemetryFeatures.None));
    }

    public void Dispose() => prompt.Requested -= Open;
}
