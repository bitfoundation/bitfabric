//+:cnd:noEmit
using System.Collections.Concurrent;
//#if (framework == 'net11.0')
using Microsoft.AspNetCore.Components.Server;
//#endif

namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// A Blazor Server circuit that drops shows its reconnect state beside the page (AppReconnectIndicator), where Blazor's
/// own reconnect modal would cover the whole page until the circuit is back: someone only reading the page keeps
/// scrolling it, sees that the server can't be reached, and gets the page back working once it can. It runs in Blazor
/// Server mode, the one with a circuit to lose.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class DroppedConnectionLeavesThePageReadableTests : AppPageTest
{
    private const int viewportWidth = 1280, viewportHeight = 720;

    /// <summary>"Reconnecting, attempt N...", with any attempt number.</summary>
    private static readonly Regex reconnectingAttempt = new(Regex.Escape(AppStrings.ReconnectReconnectingAttempt).Replace(@"\{0}", @"\d+"));

    [TestMethod]
    public async Task DroppedConnectionLeavesThePageReadable()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(
            //#if (framework == 'net11.0')
            // Only the state the page holds resumes its circuit on the next server: the copy a server keeps in a cache the
            // servers share, such as Redis, would resume it too, and hide a page that never got its state.
            configureTestWebAppServices: services => services.PostConfigure<CircuitOptions>(options => options.HybridPersistenceCache = null),
            //#endif
            configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            }).Start(TestContext.CancellationToken);

        var connection = await CircuitConnection.Route(Page);

        // A page of text, read rather than used, like the reader this is for.
        await Page.SetViewportSizeAsync(viewportWidth, viewportHeight);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        // The page is there before the connection drops: nothing renders while it is down.
        await Expect(Page.GetByRole(AriaRole.Article)).ToBeVisibleAsync();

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
        await Expect(Page.GetByRole(AriaRole.Article)).ToBeVisibleAsync();
        //#if (framework == 'net11.0')

        // A server that stops, for a deployment or an app pool recycle, asks its pages to pause their circuits
        // (See CircuitPauseOnShutdown), and the page resumes its circuit on the next server by itself, without reloading.
        // The app starts over in the resumed circuit and hands the page a new bridge (See AppJsBridge). The page has only
        // just loaded, and its circuit may hand it a bridge as late as the server stops, so the bridge before is the one the
        // page holds when the circuit is back.
        await Page.EvaluateAsync("""
            () => {
                window.sameDocument = true;
                document.addEventListener('components-reconnect-state-changed', event => {
                    if (event.detail.state === 'hide') window.bridgeBefore ??= App.jsBridgeObj;
                }, true);
            }
            """);
        var restart = server.RestartWebApp(TestContext.CancellationToken);
        await Expect(indicator).ToBeVisibleAsync();
        await restart;

        await Expect(indicator).ToBeHiddenAsync();
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The page resumed in the same document, without a reload.");

        // The circuit on the next server runs the page: a navigation through its bridge renders the next page.
        await Page.WaitForFunctionAsync("() => window.bridgeBefore !== undefined && App.jsBridgeObj !== window.bridgeBefore");
        await Page.GoToInApp(PageUrls.About);
        await Expect(Page).ToHaveTitleAsync(AppStrings.AboutPageTitle);
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The navigation ran in the same document.");
        //#endif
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
