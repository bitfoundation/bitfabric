using System.Collections.Concurrent;
using Boilerplate.Client.Core.Components;

namespace Boilerplate.Tests.Features.ServerWeb;

/// <summary>
/// Under Blazor Auto, a device whose scripts take 50 ms or more of long animation frames to start a page stays on Blazor
/// Server (See AppClientCoordinator and blazorStart.ts), though the WebAssembly download Auto runs on each of its visits writes
/// its blazor-resource-hash keys back. The CPU is slowed down twentyfold, so the measure doesn't depend on the machine running the test.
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

        var url = new Uri(server.WebAppAddress, PageUrls.Terms).ToString();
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
        await Page.WaitForFunctionAsync($"() => localStorage.getItem('{AppClientCoordinator.StayOnBlazorServerKey}') !== null");
        await Page.WaitForFunctionAsync(ResourceHashWritten, null, downloadTimeout);

        foreach (var nextVisit in new[] { 2, 3 })
        {
            visit = nextVisit;
            await Page.GotoAsync(url);
            await Page.WaitForBlazorInteractive();
            Assert.Contains(visit, circuits, $"Visit {visit} of a slow device runs on a circuit.");
            await Page.WaitForFunctionAsync(ResourceHashWritten, null, downloadTimeout);
        }
    }
}
