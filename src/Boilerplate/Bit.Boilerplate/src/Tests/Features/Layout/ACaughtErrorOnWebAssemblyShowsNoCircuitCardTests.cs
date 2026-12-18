//+:cnd:noEmit
using System.Collections.Concurrent;
using Boilerplate.Client.Core.Components;

namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// Blazor WebAssembly shows #blazor-error-ui, the card AppReconnectIndicator gives a circuit that ends on an error, for
/// every critical log, and the app logs each unexpected exception it catches and shows itself as critical. Under Blazor
/// Auto the host page carries that card for a first visit's circuit, so a later visit, on WebAssembly, had it come up over
/// an error the app had already shown, with a Reload nothing needed. It runs in Development, where the dev tools' test
/// error is there from the start.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ACaughtErrorOnWebAssemblyShowsNoCircuitCardTests : AppPageTest
{
    [TestMethod]
    public async Task ACaughtErrorOnWebAssemblyShowsNoCircuitCard()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
            // Prerendered whole, as a cached page is, the reconnect card follows Routes, which is where Blazor WebAssembly inserts the page.
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
        }).Start(TestContext.CancellationToken);

        var visit = 1;
        ConcurrentBag<int> circuits = [];
        Page.WebSocket += (_, webSocket) =>
        {
            if (webSocket.Url.Contains("/_blazor", StringComparison.Ordinal))
                circuits.Add(visit);
        };

        var circuitError = Page.Locator("#blazor-error-ui");

        // The first visit runs on a circuit and downloads the WebAssembly app meanwhile: Blazor keeps its hash under keys
        // starting with blazor-resource-hash, which tell the next visit to start WebAssembly. The circuit keeps its card.
        await Page.GotoAsync(server.WebAppAddress.ToString());
        await Page.WaitForBlazorInteractive();
        await Page.WaitForFunctionAsync("() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash'))", null, new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });
        await Expect(circuitError).ToHaveCountAsync(1);
        //#if (offlineDb != true)
        // A first visit to a server that has just started can be slow enough to keep this browser on Blazor Server.
        await Page.EvaluateAsync($"() => localStorage.removeItem('{AppClientCoordinator.StayOnBlazorServerKey}')");
        //#endif

        // Firefox closes the first visit's circuit as the reload starts, and Blazor connects it again from the page on its way out.
        Page.FrameNavigated += (_, frame) =>
        {
            if (frame == Page.MainFrame)
                visit = 2;
        };
        await Page.ReloadAsync();
        await Page.WaitForBlazorInteractive();
        Assert.Contains(1, circuits, "The first visit runs on a circuit.");
        Assert.DoesNotContain(2, circuits, "The second visit runs on WebAssembly.");

        // The dev tools open with seven taps on the header's empty space, and their first test error is an unexpected one,
        // which the app's error boundary catches and shows on its own page.
        var headersEmptySpace = Page.Locator("header .bit-spc").First;
        for (var tap = 0; tap < 7; tap++)
        {
            await headersEmptySpace.ClickAsync();
        }

        await Page.Locator("button[title='Throw test error']").ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Recover })).ToBeVisibleAsync();

        await Expect(circuitError).ToBeHiddenAsync();
    }
}
