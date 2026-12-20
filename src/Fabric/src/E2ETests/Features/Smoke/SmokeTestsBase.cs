namespace Bit.Fabric.E2ETests.Features.Smoke;

/// <summary>
/// Opens the app and proves it is not only rendered but interactive; the Web, Windows and Android classes deriving from
/// this decide where it runs.
/// </summary>
public abstract class SmokeTestsBase : AppTestBase
{
    /// <summary>
    /// Waits for AppShell's shell, then opens the header's account menu: prerendered html shows both without a .NET app
    /// behind them, but only a booted app handles the click. On the About page: the app's address leads a signed-out
    /// visitor to the sign-in page, whose header has no account menu (See StartPage).
    /// </summary>
    [TestMethod]
    public virtual async Task App_Should_BecomeInteractive()
    {
        var page = await OpenApp();

        await WaitUntilInteractive(page);

        await GoToWhenInteractive(page, PageUrls.About);

        await OpenAppMenu(page);

        // On screen, not visible: a phone-sized WebView keeps the closed menu rendered, only slid out of view.
        await Expect(page.Locator(".app-menu-callout").First).ToBeInViewportAsync();
    }
}
