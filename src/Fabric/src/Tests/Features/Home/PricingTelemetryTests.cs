using Bit.Belemetry;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.Server.Shared.Infrastructure.Services;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// What /pricing says the telemetry keeps is what a project's template keeps: the share of everything else that
/// <see cref="AppBelemetryProcessor"/> and <see cref="AppLoggingSampler"/> sample, and Belemetry's guard against error
/// floods, whose defaults the template doesn't change (bitfabric-internal/specs/home-page.md, Pricing; bitfoundation/bitfabric#128).
/// </summary>
[TestClass, TestCategory("FastTest")]
public class PricingTelemetryTests
{
    [TestMethod]
    public void ThePage_Should_SayWhatTheTemplateSamples()
    {
        Assert.AreEqual(AppPricing.TelemetryKeptPercent, (int)Math.Round(AppBelemetryProcessor.SamplingRatio * 100), "The share kept of the requests that went fine.");

        var errors = new BelemetryErrorOptions();
        Assert.AreEqual(TimeSpan.FromSeconds(AppPricing.ErrorRepeatSeconds), errors.DuplicateWindow, "The same error, once in so many seconds.");
        Assert.AreEqual(AppPricing.ErrorsPerMinute, errors.MaxPerMinute, "The most errors a minute.");
    }
}
