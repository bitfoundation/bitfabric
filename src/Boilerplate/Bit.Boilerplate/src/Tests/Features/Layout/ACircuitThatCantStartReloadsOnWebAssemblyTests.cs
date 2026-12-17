using System.Collections.Concurrent;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Core.Components.Layout;

namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// Under Blazor Auto, a page whose circuit can't start shows the error card, and the WebAssembly app keeps downloading
/// meanwhile. The card's Reload waits for that download, then starts the page on WebAssembly, which needs no circuit,
/// on a device kept on Blazor Server too (See reconnect.ts and App.razor). The test refuses every connection of a
/// circuit; only its negotiation reaches the server.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ACircuitThatCantStartReloadsOnWebAssemblyTests : AppPageTest
{
    [TestMethod]
    public async Task ACircuitThatCantStartReloadsOnWebAssembly()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        var visit = 1;
        ConcurrentBag<int> circuits = [];
        await Page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
        {
            circuits.Add(visit);
            _ = socket.CloseAsync();
        });
        // Long polling, the transport SignalR falls back to.
        await Page.RouteAsync(new Regex(@"/_blazor\?"), route => route.AbortAsync());

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());

        var errorCard = Page.Locator("#blazor-error-ui");
        await Expect(errorCard).ToBeVisibleAsync();
        Assert.Contains(1, circuits, "The first visit tried to start a circuit.");

        // A plain reload of a device kept on Blazor Server would try a circuit again.
        await Page.EvaluateAsync($"() => localStorage.setItem('{AppClientCoordinator.StayOnBlazorServerKey}', 'true')");

        // A circuit that couldn't start isn't tried again, so any circuit from here on is the next load's.
        visit = 2;
        // The Reload waits for Blazor Auto to finish downloading the WebAssembly app, then reloads.
        await Page.RunAndWaitForNavigationAsync(() => errorCard.GetByRole(AriaRole.Button).ClickAsync(),
            new() { WaitUntil = WaitUntilState.Commit, Timeout = (float)TimeSpan.FromMinutes(3).TotalMilliseconds });

        await Page.WaitForBlazorInteractive();
        Assert.DoesNotContain(2, circuits, "The Reload started the page on WebAssembly.");
        await Expect(errorCard).ToBeHiddenAsync();
        Assert.IsNull(await Page.EvaluateAsync<string?>($"() => sessionStorage.getItem('{AppReconnectIndicator.StartOnWebAssemblyKey}')"),
            "Only the load the Reload asked for starts on WebAssembly that way.");
    }
}
