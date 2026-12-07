using System.Collections.Concurrent;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// A Blazor Server circuit that drops shows its reconnect state in a corner of the page (AppReconnectIndicator), where
/// Blazor's own reconnect modal would cover the whole page until the circuit is back: someone only reading the page
/// keeps scrolling and selecting it, and still sees that the server can't be reached.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ReconnectIndicatorUITests : AppPageTest
{
    private const int viewportWidth = 1280, viewportHeight = 720;

    /// <summary>How far from the corner the indicator may start, its margin and rounding included.</summary>
    private const float cornerMargin = 48;

    /// <summary>"Reconnecting, attempt N...", with any attempt number.</summary>
    private static readonly Regex reconnectingAttempt = new(Regex.Escape(AppStrings.ReconnectReconnectingAttempt).Replace(@"\{0}", @"\d+"));

    [TestMethod]
    public async Task ADroppedCircuit_Should_ShowItsReconnectStateInACorner_AndLeaveThePageScrollable()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        var connection = await CircuitConnection.Route(Page);

        // A page of text, read rather than used, like the reader this is for.
        await Page.SetViewportSizeAsync(viewportWidth, viewportHeight);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        // The page is there before the connection drops: nothing renders while it is down.
        await Expect(AppShellPage.PageHeading(Page)).ToHaveTextAsync(AppStrings.Terms);
        await Expect(Page.GetByRole(AriaRole.Article)).ToBeVisibleAsync();

        var indicator = Page.Locator("#components-reconnect-modal");

        await connection.Drop();

        await Expect(indicator).ToBeVisibleAsync();
        await Expect(indicator).ToHaveAttributeAsync("role", "status");
        await Expect(indicator.GetByText(AppStrings.ReconnectConnectionLost, new() { Exact = true })).ToBeVisibleAsync();
        // The attempt number follows Blazor's attempts, and only the state it is in shows.
        await Expect(indicator).ToContainTextAsync(reconnectingAttempt, new() { UseInnerText = true });
        await Expect(indicator.GetByText(AppStrings.ReconnectFailed, new() { Exact = true })).ToBeHiddenAsync();

        var box = await indicator.BoundingBoxAsync() ?? throw new AssertFailedException("The indicator has no box.");
        Assert.IsLessThanOrEqualTo(cornerMargin, box.X, "The indicator starts at the bottom-start corner, the left one in a left-to-right page.");
        Assert.IsGreaterThanOrEqualTo((float)viewportHeight - cornerMargin, box.Y + box.Height, "The indicator sits at the bottom of the page.");
        Assert.IsLessThanOrEqualTo((float)viewportWidth / 2, box.Width, "The indicator is small: most of the page stays in sight.");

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
    }

    /// <summary>
    /// A static page, one with [ExcludeFromInteractiveRouting] such as /llms-full, has no indicator. An enhanced navigation
    /// from it to an interactive page brings one into the same document, which follows Blazor's attempts as well.
    /// </summary>
    [TestMethod]
    public async Task AnIndicatorAnEnhancedNavigationBringsIn_Should_FollowTheAttempts()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        var connection = await CircuitConnection.Route(Page);
        var indicator = Page.Locator("#components-reconnect-modal");

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.LlmsFull).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(indicator).ToHaveCountAsync(0);
        await Page.EvaluateAsync("() => window.sameDocument = true");

        await Page.Locator("header").GetByRole(AriaRole.Link, new() { Name = "bit Fabric", Exact = true }).ClickAsync();
        await connection.Connected.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken);
        await Page.WaitForBlazorInteractive();
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The home page came by an enhanced navigation, into the same document.");
        await Expect(indicator).ToHaveCountAsync(1);

        await connection.Drop();

        await Expect(indicator).ToContainTextAsync(reconnectingAttempt, new() { UseInnerText = true });
    }

    /// <summary>
    /// A server that no longer has the circuit, such as one that restarted, rejects the reconnect once Blazor has failed to
    /// resume it too, and the page then reloads by itself rather than asking the reader to. Blazor reloads on its own only
    /// with its built-in modal: on the app's indicator it just sets the rejected class and raises the event, as here.
    /// </summary>
    [TestMethod]
    public async Task AReconnectTheServerRejects_Should_ReloadThePageByItself()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        var connection = await CircuitConnection.Route(Page);
        var indicator = Page.Locator("#components-reconnect-modal");

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.EvaluateAsync("() => window.sameDocument = true");

        await connection.Drop();
        await Expect(indicator).ToContainTextAsync(reconnectingAttempt, new() { UseInnerText = true });

        connection.Restore();
        await indicator.EvaluateAsync("""
            indicator => {
                indicator.classList.add('components-reconnect-rejected');
                indicator.dispatchEvent(new CustomEvent('components-reconnect-state-changed', { detail: { state: 'rejected' } }));
            }
            """);

        await Page.WaitForFunctionAsync("() => window.sameDocument !== true");
        await Page.WaitForBlazorInteractive();
        await Expect(AppShellPage.PageHeading(Page)).ToHaveTextAsync(AppStrings.Terms);
        await Expect(indicator).ToBeHiddenAsync();
    }

    /// <summary>
    /// A server that stops, for a deployment or an app pool recycle, asks its pages to pause their circuits
    /// (See CircuitPauseOnShutdown), and each page resumes its circuit on the next server by itself, without reloading.
    /// </summary>
    [TestMethod]
    public async Task AServerThatRestarts_Should_LeaveItsPagesWorking_WithoutReloadingThem()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        var indicator = Page.Locator("#components-reconnect-modal");

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.EvaluateAsync("() => window.sameDocument = true");

        var restart = server.RestartWebApp(TestContext.CancellationToken);
        await Expect(indicator).ToBeVisibleAsync();
        await restart;

        await Expect(indicator).ToBeHiddenAsync();
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The page resumed in the same document, without a reload.");

        // The circuit on the next server runs the page: a navigation through it renders the next page.
        await Page.EvaluateAsync($"() => Blazor.navigateTo('{PageUrls.OpenSourceLicenses}')");
        await Expect(AppShellPage.PageHeading(Page)).ToHaveTextAsync(AppStrings.OpenSourceLicensesTitle);
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The navigation ran in the same document.");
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
        private readonly TaskCompletionSource connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool isDropped;

        /// <summary>Done once the page's circuit has opened its socket.</summary>
        public Task Connected => connected.Task;

        public static async Task<CircuitConnection> Route(IPage page)
        {
            var connection = new CircuitConnection();

            await page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
            {
                if (Volatile.Read(ref connection.isDropped))
                    return;

                connection.sockets.Enqueue(socket);
                socket.ConnectToServer();
                connection.connected.TrySetResult();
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
