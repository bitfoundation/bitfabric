using System.Globalization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Boilerplate.LandingPage.Tests.Features;

/// <summary>
/// In Development the landing page runs on Blazor Server (See RenderModeTests), whose circuit talks over a WebSocket
/// request that carries no Referer and no culture in its address. Told nothing, the circuit ran in English, and Routes
/// reloaded a Persian page to start it in Persian, which ran it in English again: the page reloaded about once a second.
/// </summary>
[TestClass]
public class CircuitCultureTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task APersianPage_Should_RunItsCircuitInPersian_AndLoadOnlyOnce()
    {
        if (LandingCultures.InvariantGlobalization)
        {
            Assert.Inconclusive("The landing page is in English only.");
            return;
        }

        var circuitCulture = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var landing = await new LandingTestServer().Start(after: services => services.AddSingleton<CircuitHandler>(new CultureRecorder(circuitCulture)));

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();
        var loads = 0;
        page.Load += (_, _) => Interlocked.Increment(ref loads);

        var persian = LandingCultures.Supported.Single(supported => supported.Culture.Name == "fa-IR").Culture;
        await page.GotoAsync(new Uri(landing.Address, LandingCultures.Localize(LandingSites.All[0].Path, persian)).ToString());

        Assert.AreEqual("fa-IR", await circuitCulture.Task.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken), "The circuit runs in the page's culture.");
        await page.WaitForLoadStateAsync(Microsoft.Playwright.LoadState.NetworkIdle);
        Assert.AreEqual(1, Volatile.Read(ref loads), "The page loads once, not again to start its circuit in Persian.");
    }

    /// <summary>The culture the first circuit runs in.</summary>
    private sealed class CultureRecorder(TaskCompletionSource<string> culture) : CircuitHandler
    {
        public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            culture.TrySetResult(CultureInfo.CurrentUICulture.Name);

            return Task.CompletedTask;
        }
    }
}
