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

    [TestMethod]
    public async Task ADroppedCircuit_Should_ShowItsReconnectStateInACorner_AndLeaveThePageScrollable()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        // Every socket of the circuit goes through the test, so it can drop one. While the connection stays dropped, a
        // reconnect attempt reaches no server: its negotiation is refused, and a socket it opens is never answered.
        var sockets = new ConcurrentQueue<IWebSocketRoute>();
        var isDropped = false;
        await Page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
        {
            if (Volatile.Read(ref isDropped))
                return;

            sockets.Enqueue(socket);
            socket.ConnectToServer();
        });
        await Page.RouteAsync(new Regex("/_blazor"), route => Volatile.Read(ref isDropped) ? route.AbortAsync() : route.ContinueAsync());

        // A page of text, read rather than used, like the reader this is for.
        await Page.SetViewportSizeAsync(viewportWidth, viewportHeight);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        // The page is there before the connection drops: nothing renders while it is down.
        await Expect(AppShellPage.PageHeading(Page)).ToHaveTextAsync(AppStrings.Terms);
        await Expect(Page.GetByRole(AriaRole.Article)).ToBeVisibleAsync();

        var indicator = Page.Locator("#components-reconnect-modal");

        Volatile.Write(ref isDropped, true);
        foreach (var socket in sockets)
        {
            await socket.CloseAsync();
        }

        await Expect(indicator).ToBeVisibleAsync();
        await Expect(indicator).ToHaveAttributeAsync("role", "status");
        await Expect(indicator.GetByText(AppStrings.ReconnectConnectionLost, new() { Exact = true })).ToBeVisibleAsync();
        // The attempt number follows Blazor's attempts, and only the state it is in shows.
        await Expect(indicator).ToContainTextAsync(new Regex(Regex.Escape(AppStrings.ReconnectReconnectingAttempt).Replace(@"\{0}", @"\d+")), new() { UseInnerText = true });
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
        Volatile.Write(ref isDropped, false);
        await Expect(indicator).ToBeHiddenAsync();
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
}
