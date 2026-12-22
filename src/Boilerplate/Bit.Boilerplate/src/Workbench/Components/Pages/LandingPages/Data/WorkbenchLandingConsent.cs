using Bit.Belemetry;
using Boilerplate.LandingPage.Client.Infrastructure.Services;

namespace Boilerplate.Workbench.Components.Pages.LandingPages.Data;

/// <summary>
/// The visitor's answer to the landing page's consent banner, which the view's Consent switch gives or leaves open. It is the
/// view's alone, so an answer never changes what the Workbench itself reports.
/// </summary>
public partial class WorkbenchLandingConsent : IBelemetryConsent
{
    public const string Switch = "consent";

    public const string FirstVisit = "first-visit";

    [AutoInject] private WorkbenchScenarioState scenarioState = default!;

    private BelemetryFeatures? picked;

    public event EventHandler? Changed;

    public BelemetryFeatures Available => BelemetryFeatures.All;

    public BelemetryFeatures Granted => picked ?? (IsDecided ? LandingConsentPrompt.Always | LandingConsentPrompt.Analytics : LandingConsentPrompt.Always);

    public bool IsDecided => picked is not null || scenarioState.Scenario.GetSwitch(Switch) is not FirstVisit;

    public bool IsGranted(BelemetryFeatures feature) => Granted.HasFlag(feature);

    public ValueTask SetAsync(BelemetryFeatures features)
    {
        picked = features;
        Changed?.Invoke(this, EventArgs.Empty);

        return ValueTask.CompletedTask;
    }

    public ValueTask GrantAsync(BelemetryFeatures features) => SetAsync(Granted | features);

    public ValueTask RevokeAsync(BelemetryFeatures features) => SetAsync(Granted & ~features);

    public ValueTask RefreshAsync() => ValueTask.CompletedTask;
}
