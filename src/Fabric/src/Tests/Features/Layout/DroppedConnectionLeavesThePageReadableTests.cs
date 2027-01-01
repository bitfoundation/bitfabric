using System.Collections.Concurrent;
using ZiggyCreatures.Caching.Fusion;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// A Blazor Server circuit that drops shows its reconnect state beside the page (AppReconnectIndicator), where Blazor's
/// own reconnect modal would cover the whole page until the circuit is back: someone only reading the page keeps
/// scrolling it, sees that the server can't be reached, and gets the page back working once it can. It runs in Blazor
/// Server mode, the one with a circuit to lose.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class DroppedConnectionLeavesThePageReadableTests : AppPageTest
{
    // Short enough for the About page to scroll
    private const int viewportWidth = 1280, viewportHeight = 360;

    /// <summary>"Reconnecting, attempt N...", with any attempt number.</summary>
    private static readonly Regex reconnectingAttempt = new(Regex.Escape(AppStrings.ReconnectReconnectingAttempt).Replace(@"\{0}", @"\d+"));

    [TestMethod]
    public async Task DroppedConnectionLeavesThePageReadable()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
        }).Start(TestContext.CancellationToken);

        var connection = await CircuitConnection.Route(Page);

        // A page read rather than used, like the reader this is for.
        await Page.SetViewportSizeAsync(viewportWidth, viewportHeight);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        // The page is there before the connection drops: nothing renders while it is down.
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = AppStrings.AboutThisAppTitle })).ToBeVisibleAsync();

        var indicator = Page.Locator("#components-reconnect-modal");

        await connection.Drop();

        await Expect(indicator).ToBeVisibleAsync();
        await Expect(indicator).ToHaveAttributeAsync("role", "status");
        await Expect(indicator.GetByText(AppStrings.ReconnectConnectionLost, new() { Exact = true })).ToBeVisibleAsync();
        // The attempt number follows Blazor's attempts, and only the state it is in shows.
        await Expect(indicator).ToContainTextAsync(reconnectingAttempt, new() { UseInnerText = true });
        await Expect(indicator.GetByText(AppStrings.ReconnectFailed, new() { Exact = true })).ToBeHiddenAsync();

        // Nothing covers the page: the middle of it is the page itself, and the mouse wheel scrolls it there.
        const int x = viewportWidth / 2, y = viewportHeight / 2;
        Assert.IsFalse(await Page.EvaluateAsync<bool>($"() => (window.scrollProbe = document.elementFromPoint({x}, {y})).closest('#components-reconnect-modal') !== null"),
            "The middle of the page is not under the reconnect state.");

        var scrolledBefore = await Page.EvaluateAsync<double>(scrolledUnderTheProbe);
        await Page.Mouse.MoveAsync(x, y);
        await Page.Mouse.WheelAsync(0, 600);
        await Page.WaitForFunctionAsync($"before => ({scrolledUnderTheProbe})() > before", scrolledBefore);

        // Once the server can be reached again, the circuit reconnects and the indicator goes away.
        connection.Restore();
        await Expect(indicator).ToBeHiddenAsync();

        // A server that no longer has the circuit, such as one that restarted, rejects the reconnect once Blazor has failed
        // to resume it too. On the app's indicator Blazor only sets the rejected class and raises the event, as here, and
        // the page reloads by itself rather than asking the reader to.
        await Page.EvaluateAsync("() => window.sameDocument = true");
        await indicator.EvaluateAsync("""
            indicator => {
                indicator.classList.add('components-reconnect-rejected');
                indicator.dispatchEvent(new CustomEvent('components-reconnect-state-changed', { detail: { state: 'rejected' } }));
            }
            """);
        await Page.WaitForFunctionAsync("() => window.sameDocument !== true");
        await Page.WaitForBlazorInteractive();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = AppStrings.AboutThisAppTitle })).ToBeVisibleAsync();

        // A server that stops, for a deployment or an app pool recycle, asks its pages to pause their circuits
        // (See CircuitPauseOnShutdown), and the page resumes its circuit on the next server by itself. The app starts over
        // in the resumed circuit and hands the page a new bridge (See AppJsBridge).
        await Page.WaitForFunctionAsync("() => App.jsBridgeObj !== undefined");
        await Page.EvaluateAsync("() => { window.sameDocument = true; window.bridgeBefore = App.jsBridgeObj; }");
        var restart = server.RestartWebApp(TestContext.CancellationToken);
        await Expect(indicator).ToBeVisibleAsync();
        await restart;

        await Expect(indicator).ToBeHiddenAsync();
        await Page.WaitForFunctionAsync("() => window.App?.jsBridgeObj !== undefined && App.jsBridgeObj !== window.bridgeBefore");
        // Blazor closes the connection of a busy circuit before the circuit's state reaches the page (dotnet/aspnetcore#71240).
        // A cache the servers share, such as Redis, still has that state for the next server; without one, the page reloads
        // by itself instead.
        if (server.WebApp.Services.GetRequiredService<IFusionCache>().HasDistributedCache)
        {
            Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The page resumed in the same document, without a reload.");
        }

        // The circuit on the next server runs the page: a navigation through its bridge renders the next page.
        await Page.EvaluateAsync("() => window.sameDocument = true");
        await Page.GoToInApp(PageUrls.SignIn);
        await Expect(Page).ToHaveTitleAsync(AppStrings.SignInPageTitle);
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The navigation ran in the same document.");
    }

    /// <summary>
    /// Blazor stops after some six minutes of tries. A server away for longer finds the page connected again soon after it
    /// is back, in the same document, without a press or a reload.
    /// </summary>
    [TestMethod]
    public async Task APageInSight_Should_ConnectAgainByItselfAfterBlazorsLastTry()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
        }).Start(TestContext.CancellationToken);

        var connection = await CircuitConnection.Route(Page);

        await Page.Clock.InstallAsync();
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.EvaluateAsync("() => window.sameDocument = true");

        var indicator = Page.Locator("#components-reconnect-modal");
        var outOfReach = indicator.GetByText(AppStrings.ReconnectFailed, new() { Exact = true });

        await connection.Drop();
        await Expect(indicator).ToBeVisibleAsync();

        for (var halfMinutes = 0; halfMinutes < 30 && await outOfReach.IsVisibleAsync() is false; halfMinutes++)
        {
            await Page.Clock.RunForAsync(30_000);
        }
        await Expect(outOfReach).ToBeVisibleAsync();

        connection.Restore();
        await Page.Clock.RunForAsync(30_000);

        await Expect(indicator).ToBeHiddenAsync();
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The page connected again in the same document.");
    }

    /// <summary>
    /// How far everything that scrolls the element in the middle of the page has scrolled: the element itself, when the
    /// middle falls on a scrolling container's own space, the app shell's main part and the document.
    /// </summary>
    private const string scrolledUnderTheProbe = """
        () => {
            let scrolled = 0;
            for (let element = window.scrollProbe; element; element = element.parentElement) {
                scrolled += element.scrollTop;
            }
            return scrolled;
        }
        """;

    /// <summary>
    /// Every socket of the page's circuit, through the test, so it can drop the connection. While the connection stays
    /// dropped, a reconnect attempt reaches no server: its negotiation is refused, and a socket it opens is never answered.
    /// </summary>
    private sealed class CircuitConnection
    {
        private readonly ConcurrentQueue<IWebSocketRoute> sockets = new();
        private bool isDropped;

        public static async Task<CircuitConnection> Route(IPage page)
        {
            var connection = new CircuitConnection();

            await page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
            {
                if (Volatile.Read(ref connection.isDropped))
                    return;

                connection.sockets.Enqueue(socket);
                socket.ConnectToServer();
            });
            await page.RouteAsync(new Regex("/_blazor"), route => Volatile.Read(ref connection.isDropped) ? route.AbortAsync() : route.ContinueAsync());

            return connection;
        }

        public async Task Drop()
        {
            Volatile.Write(ref isDropped, true);

            foreach (var socket in sockets)
            {
                await socket.CloseAsync();
            }
        }

        public void Restore() => Volatile.Write(ref isDropped, false);
    }
}
