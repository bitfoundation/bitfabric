using Bit.Belemetry;

namespace Boilerplate.LandingPage.Client.Infrastructure.Services;

public sealed class LandingConsentPrompt
{
    /// <summary>The errors and how fast the site runs, reported from the first moment as a legitimate interest, whatever the visitor picks.</summary>
    public const BelemetryFeatures Always = BelemetryFeatures.Errors | BelemetryFeatures.Logs | BelemetryFeatures.Traces | BelemetryFeatures.Dependencies | BelemetryFeatures.Monitoring;

    /// <summary>What follows one visitor across pages and visits, which only their consent turns on.</summary>
    public const BelemetryFeatures Analytics = BelemetryFeatures.PageViews | BelemetryFeatures.Interactions | BelemetryFeatures.Sessions | BelemetryFeatures.Events;

    public event Action? Requested;

    public void Open() => Requested?.Invoke();
}
