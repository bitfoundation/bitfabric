using Bit.Belemetry;
using Microsoft.Extensions.Options;

namespace Boilerplate.WorkbenchTests.Features.Hosting;

/// <summary>
/// The Workbench has no consent banner, and in dev mode it is what a guest of a shared link opens too, so what a browser sends
/// without being asked is the same there as in the apps before a yes. Not in parallel: <see cref="AppEnvironment"/> is one for the
/// whole process.
/// </summary>
[TestClass, TestCategory("UnitTest"), DoNotParallelize]
public class WorkbenchVisitorTelemetryTests
{
    private readonly string environmentBefore = AppEnvironment.Current;

    [TestCleanup]
    public void Cleanup() => AppEnvironment.Set(environmentBefore);

    [TestMethod]
    [DataRow("Development", true)]
    [DataRow("Production", false)]
    public async Task ABrowserThatWasNotAsked_Should_SendNoAnalytics(string environmentName, bool isDevMode)
    {
        await using var app = WorkbenchTestServer.CreateBuilder(isDevMode, environmentName).Build();

        var consent = app.Services.GetRequiredService<IOptions<BelemetryOptions>>().Value.Consent.Default;

        Assert.AreEqual(BelemetryFeatures.None, consent & BelemetryFeatures.Analytics);
        Assert.AreEqual(ConsentService.TelemetryWithoutAnalytics, consent, "What troubleshooting needs is still sent.");
    }
}
