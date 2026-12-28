//+:cnd:noEmit
using Microsoft.AspNetCore.Components.Server.Circuits;
using Boilerplate.LandingPage.Client.Components;
using Boilerplate.LandingPage.Client.Resources;

namespace Boilerplate.LandingPage.Tests.Features;

/// <summary>
/// Under Blazor Auto, a device whose scripts take 50 ms or more of long animation frames to start a page stays on Blazor
/// Server (See LandingClientCoordinator and landing.js), though the WebAssembly download Auto runs on each of its visits
/// writes blazor-resource-hash back. Chromium's CPU is slowed down twentyfold, so the measure doesn't depend on the machine
/// running the test.
/// </summary>
[TestClass]
public class SlowDeviceTests
{
    private const string ResourceHashWritten = "() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash') && k.endsWith('.bak') === false)";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ASlowDevice_Should_StayOnBlazorServer()
    {
        using var circuits = new SemaphoreSlim(0);
        await using var landing = await new LandingTestServer().Start(
            before: builder => builder.Configuration["WebAppRender:BlazorMode"] = "BlazorAuto",
            after: services => services.AddSingleton<CircuitHandler>(new CircuitCounter(circuits)));

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        await using var context = await chromium.NewContextAsync();
        var page = await context.NewPageAsync();
        var devTools = await context.NewCDPSessionAsync(page);
        await devTools.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = 20 });

        var url = new Uri(landing.Address, LandingSites.All[0].Path).ToString();
        var downloadTimeout = new Microsoft.Playwright.PageWaitForFunctionOptions { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds };

        await page.GotoAsync(url);
        Assert.IsTrue(await circuits.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken), "A first visit runs on a circuit.");
        await page.WaitForFunctionAsync($"() => localStorage.getItem('{LandingClientCoordinator.StayOnBlazorServerKey}') !== null");
        await page.WaitForFunctionAsync(ResourceHashWritten, null, downloadTimeout);

        foreach (var visit in new[] { 2, 3, 4, 5 })
        {
            // On Blazor Server every device measures fast, which alone doesn't send it back to WebAssembly
            if (visit is 4)
            {
                await devTools.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = 1 });
            }

            await page.GotoAsync(url);
            Assert.IsTrue(await circuits.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken), $"Visit {visit} of a slow device runs on a circuit.");
            await page.WaitForFunctionAsync(ResourceHashWritten, null, downloadTimeout);
        }
    }

    //#if (framework == 'net11.0')
    /// <summary>
    /// A browser without a WebAssembly feature .NET's runtime needs, such as Safari 17 or Chrome 109, stays on Blazor Server too
    /// (See landing.js). This one has every feature and is made to say it has none.
    /// </summary>
    [TestMethod]
    public async Task ABrowserThatCantRunWebAssembly_Should_StayOnBlazorServer()
    {
        using var circuits = new SemaphoreSlim(0);
        await using var landing = await new LandingTestServer().Start(
            before: builder => builder.Configuration["WebAppRender:BlazorMode"] = "BlazorAuto",
            after: services => services.AddSingleton<CircuitHandler>(new CircuitCounter(circuits)));

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();
        await page.AddInitScriptAsync("WebAssembly.validate = () => false;");

        foreach (var visit in new[] { 1, 2, 3 })
        {
            await page.GotoAsync(new Uri(landing.Address, LandingSites.All[0].Path).ToString());
            Assert.IsTrue(await circuits.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken), $"Visit {visit} runs on a circuit.");
            await page.WaitForFunctionAsync(ResourceHashWritten, null,
                new Microsoft.Playwright.PageWaitForFunctionOptions { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });

            // The mark of a slow device keeps it on Blazor Server too, and the machine running the test can be that slow.
            await page.EvaluateAsync($"() => localStorage.removeItem('{LandingClientCoordinator.StayOnBlazorServerKey}')");
        }
    }
    //#endif

    /// <summary>
    /// A browser that blocks the site's data throws whenever its storage is read, which Blazor Auto does to choose where a visit
    /// runs (See landing.js).
    /// </summary>
    [TestMethod]
    public async Task ABrowserThatRefusesStorage_Should_RunThePage()
    {
        await using var landing = await new LandingTestServer().Start(before: builder => builder.Configuration["WebAppRender:BlazorMode"] = "BlazorAuto");

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();
        await page.AddInitScriptAsync("""
            for (const name of ['localStorage', 'sessionStorage']) {
                Object.defineProperty(window, name, { configurable: true, get() { throw new DOMException('Access is denied for this document.', 'SecurityError'); } });
            }
            """);

        await page.GotoAsync(new Uri(landing.Address, LandingSites.All[0].Path).ToString());

        // Its question about statistics shows once the page runs, and answering it takes it away
        await page.GetByRole(Microsoft.Playwright.AriaRole.Button, new() { Name = LandingStrings.ConsentReject }).ClickAsync(new() { Timeout = 60_000 });
        await Microsoft.Playwright.Assertions.Expect(page.Locator(".lp-consent")).ToHaveCountAsync(0);

        Assert.IsFalse(await page.Locator("#blazor-error-ui").IsVisibleAsync(), "The page runs without an error.");
    }

    /// <summary>
    /// A device kept on Blazor Server whose circuit can't start, as when the server is out of reach, gets the error card. Its
    /// Reload puts the keys landing.js set aside back and removes the device's mark, and the page starts on WebAssembly, which
    /// needs no circuit (See landing.js). The test refuses every connection of a circuit; only its negotiation reaches the server.
    /// </summary>
    [TestMethod]
    public async Task ACircuitThatCantStart_Should_ReloadOnWebAssembly()
    {
        await using var landing = await new LandingTestServer().Start(before: builder => builder.Configuration["WebAppRender:BlazorMode"] = "BlazorAuto");

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();

        var circuitTried = false;
        await page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
        {
            circuitTried = true;
            _ = socket.CloseAsync();
        });
        // Long polling, the transport SignalR falls back to
        await page.RouteAsync(new Regex(@"/_blazor\?"), route => route.AbortAsync());

        const string resourceHashSetAside = "() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash') && k.endsWith('.bak'))";
        var errorCard = page.Locator("#blazor-error-ui");
        var timeout = new Microsoft.Playwright.PageWaitForFunctionOptions { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds };

        // The first visit downloads the WebAssembly site while its circuit fails to start
        await page.GotoAsync(new Uri(landing.Address, LandingSites.All[0].Path).ToString());
        await errorCard.WaitForAsync();
        await page.WaitForFunctionAsync(ResourceHashWritten, null, timeout);

        // .NET 10 starts WebAssembly on this visit once its circuit has failed, and LandingClientCoordinator there can remove
        // the mark before the reload, as it does in a browser that reports no long animation frames. It goes in as the reload's
        // page starts.
        await page.AddInitScriptAsync($$"""
            if (sessionStorage.getItem('kept-on-blazor-server') === null) {
                sessionStorage.setItem('kept-on-blazor-server', 'true');
                localStorage.setItem('{{LandingClientCoordinator.StayOnBlazorServerKey}}', 'true');
            }
            """);

        await page.ReloadAsync();
        await errorCard.WaitForAsync();
        Assert.IsTrue(await page.EvaluateAsync<bool>(resourceHashSetAside), "landing.js set the keys aside rather than removing them.");

        // A circuit that couldn't start isn't tried again, so any circuit from here on is the next load's
        circuitTried = false;
        await page.EvaluateAsync("() => window.beforeReload = true");
        await errorCard.GetByRole(Microsoft.Playwright.AriaRole.Button).ClickAsync();

        await page.WaitForFunctionAsync("() => window.beforeReload === undefined && globalThis.getDotnetRuntime?.(0) !== undefined", null, timeout);
        Assert.IsFalse(circuitTried, "The Reload started the page on WebAssembly.");
        Assert.IsFalse(await errorCard.IsVisibleAsync(), "The page runs.");
        Assert.IsFalse(await page.EvaluateAsync<bool>(resourceHashSetAside), "The Reload put the keys back.");
    }

    private sealed class CircuitCounter(SemaphoreSlim circuits) : CircuitHandler
    {
        public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            circuits.Release();

            return Task.CompletedTask;
        }
    }
}
