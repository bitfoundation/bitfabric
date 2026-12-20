using System.Collections.Concurrent;
using Bit.Fabric.Client.Core.Components;
using Bit.Fabric.LandingPage.Client.Components;
using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// Under Blazor Auto, a device kept on Blazor Server has the WebAssembly app's blazor-resource-hash keys set aside with
/// .bak before each start (See App.razor), so a page whose circuit can't start shows the error card. Its Reload puts the
/// keys back and removes the device's mark, and the page starts on WebAssembly, which needs no circuit (See reconnect.ts,
/// and landing.js on the landing page).
/// The test refuses every connection of a circuit; only its negotiation reaches the server.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ACircuitThatCantStartReloadsOnWebAssemblyTests : AppPageTest
{
    private const string ResourceHashWritten = "() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash') && k.endsWith('.bak') === false)";
    private const string ResourceHashSetAside = "() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash') && k.endsWith('.bak'))";

    [TestMethod]
    public async Task ACircuitThatCantStartReloadsOnWebAssembly()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        await ReloadsOnWebAssembly(new Uri(server.WebAppAddress, PageUrls.About), AppClientCoordinator.StayOnBlazorServerKey);
    }

    [TestMethod]
    public async Task TheSitesCircuitThatCantStartReloadsOnWebAssembly()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
        }).Start(TestContext.CancellationToken);

        await ReloadsOnWebAssembly(new Uri(server.Address, LandingRoutes.About), LandingClientCoordinator.StayOnBlazorServerKey);
    }

    private async Task ReloadsOnWebAssembly(Uri page, string stayOnBlazorServerKey)
    {
        var visit = 1;
        ConcurrentBag<int> circuits = [];
        await Page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
        {
            circuits.Add(visit);
            _ = socket.CloseAsync();
        });
        // Long polling, the transport SignalR falls back to.
        await Page.RouteAsync(new Regex(@"/_blazor\?"), route => route.AbortAsync());

        var errorCard = Page.Locator("#blazor-error-ui");

        // The first visit downloads the WebAssembly app while its circuit fails to start.
        await Page.GotoAsync(page.ToString());
        await Expect(errorCard).ToBeVisibleAsync();
        await Page.WaitForFunctionAsync(ResourceHashWritten, null, new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });
        Assert.Contains(1, circuits, "The first visit tried to start a circuit.");

        // .NET 10 starts WebAssembly on this visit once its circuit has failed, and the coordinator there can remove the mark
        // before the reload, as it does in Firefox, which reports no long animation frames. It goes in as the reload's page starts.
        await Page.AddInitScriptAsync($$"""
            if (sessionStorage.getItem('kept-on-blazor-server') === null) {
                sessionStorage.setItem('kept-on-blazor-server', 'true');
                localStorage.setItem('{{stayOnBlazorServerKey}}', 'true');
            }
            """);

        visit = 2;
        await Page.ReloadAsync();
        await Expect(errorCard).ToBeVisibleAsync();
        Assert.Contains(2, circuits, "A device kept on Blazor Server tries a circuit.");
        Assert.IsTrue(await Page.EvaluateAsync<bool>(ResourceHashSetAside), "App.razor set the keys aside rather than removing them.");

        // A circuit that couldn't start isn't tried again, so any circuit from here on is the next load's.
        visit = 3;
        await Page.RunAndWaitForNavigationAsync(() => errorCard.GetByRole(AriaRole.Button).ClickAsync(), new() { WaitUntil = WaitUntilState.Commit });

        await Page.WaitForBlazorInteractive();
        Assert.DoesNotContain(3, circuits, "The Reload started the page on WebAssembly.");
        await Expect(errorCard).ToBeHiddenAsync();
        Assert.IsFalse(await Page.EvaluateAsync<bool>(ResourceHashSetAside), "The Reload put the keys back.");
    }
}
