using System.Collections.Concurrent;
using Bit.Fabric.Client.Core.Components;
using Bit.Fabric.LandingPage.Client.Components;
using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.ServerWeb;

/// <summary>
/// Under Blazor Auto, a device whose scripts take 50 ms or more of long animation frames to start a page stays on Blazor
/// Server (See AppClientCoordinator and blazorStart.ts, and the landing page's LandingClientCoordinator and landing.js), though the
/// WebAssembly download Auto runs on each of its visits writes blazor-resource-hash back. The CPU is slowed down twentyfold,
/// so the measure doesn't depend on the machine running the test.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class SlowDeviceStaysOnBlazorServerTests : AppPageTest
{
    private const string ResourceHashWritten = "() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash') && k.endsWith('.bak') === false)";

    [TestMethod]
    public async Task SlowDeviceStaysOnBlazorServer()
    {
        if (Microsoft.Playwright.TestAdapter.PlaywrightSettingsProvider.BrowserName is not Microsoft.Playwright.BrowserType.Chromium)
            Assert.Inconclusive("Only chromium measures long animation frames and slows its CPU down for a test.");

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        await VisitThreeTimesOnASlowDevice(new Uri(server.WebAppAddress, PageUrls.About), AppClientCoordinator.StayOnBlazorServerKey);
    }

    [TestMethod]
    public async Task TheSitesSlowDeviceStaysOnBlazorServer()
    {
        if (Microsoft.Playwright.TestAdapter.PlaywrightSettingsProvider.BrowserName is not Microsoft.Playwright.BrowserType.Chromium)
            Assert.Inconclusive("Only chromium measures long animation frames and slows its CPU down for a test.");

        await using var server = new LandingTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
        }).Start(TestContext.CancellationToken);

        await VisitThreeTimesOnASlowDevice(new Uri(server.Address, LandingRoutes.About), LandingClientCoordinator.StayOnBlazorServerKey, fastVisits: [4, 5]);
    }

    /// <param name="fastVisits">
    /// Further visits, with the CPU at its own speed: on Blazor Server every device measures fast, which alone doesn't send it back to WebAssembly.
    /// </param>
    private async Task VisitThreeTimesOnASlowDevice(Uri page, string stayOnBlazorServerKey, int[]? fastVisits = null)
    {
        var url = page.ToString();
        var downloadTimeout = new PageWaitForFunctionOptions { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds };

        var visit = 1;
        ConcurrentBag<int> circuits = [];
        Page.WebSocket += (_, webSocket) =>
        {
            if (webSocket.Url.Contains("/_blazor", StringComparison.Ordinal))
                circuits.Add(visit);
        };

        var devTools = await Context.NewCDPSessionAsync(Page);
        await devTools.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = 20 });

        await Page.GotoAsync(url);
        await Page.WaitForFunctionAsync($"() => localStorage.getItem('{stayOnBlazorServerKey}') !== null");
        await Page.WaitForFunctionAsync(ResourceHashWritten, null, downloadTimeout);

        foreach (var nextVisit in (int[])[2, 3, .. fastVisits ?? []])
        {
            visit = nextVisit;
            if (visit == fastVisits?[0])
            {
                await devTools.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = 1 });
            }
            await Page.GotoAsync(url);
            await Page.WaitForBlazorInteractive();
            Assert.Contains(visit, circuits, $"Visit {visit} of a slow device runs on a circuit.");
            await Page.WaitForFunctionAsync(ResourceHashWritten, null, downloadTimeout);
        }
    }
}
