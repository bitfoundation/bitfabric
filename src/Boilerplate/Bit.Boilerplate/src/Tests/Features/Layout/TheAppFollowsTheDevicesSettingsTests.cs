namespace Boilerplate.Tests.Features.Layout;

/// <summary>What someone set on their device or in their browser - larger letters, less motion - reaches the app's pages.</summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheAppFollowsTheDevicesSettingsTests : AppPageTest
{
    [TestMethod]
    public async Task TheTextUnderAnInvalidField_Should_GrowWithTheBrowsersTextSize()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText }).ClickAsync();

        var message = Page.Locator(".validation-message");
        await Expect(message).ToHaveCSSAsync("font-size", "12px");

        await Page.AddStyleTagAsync(new() { Content = "html { font-size: 32px; }" });
        await Expect(message).ToHaveCSSAsync("font-size", "24px");
        await Expect(message).ToHaveCSSAsync("line-height", "32px");
    }

    [TestMethod]
    public async Task ReducedMotion_Should_StopTheScrollingsGlideAndTheLoadingDots()
    {
        await using var server = new AppTestServer(Context);
        // Without prerendering, the page keeps its loading dots behind the app.
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "false").Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString());

        var page = Page.Locator("html");
        var dot = Page.Locator(".bit-lds-grid div").First;
        await Expect(page).ToHaveCSSAsync("scroll-behavior", "smooth");
        await Expect(dot).ToHaveCSSAsync("animation-name", "bit-lds-grid");

        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await Expect(page).ToHaveCSSAsync("scroll-behavior", "auto");
        await Expect(dot).ToHaveCSSAsync("animation-name", "none");
    }

    /// <summary>Chromium has no iPhone's system font, so the page reads its size from what the test sets.</summary>
    [TestMethod]
    public async Task AnIPhonesTextSize_Should_EnlargeThePagesText()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.AddInitScriptAsync("""
            window.systemBody = 23;
            Object.defineProperty(navigator, 'userAgent', { get: () => 'Mozilla/5.0 (iPhone; CPU iPhone OS 26_0 like Mac OS X)' });
            const supports = CSS.supports;
            CSS.supports = (...query) => query[1] === '-apple-system-body' || supports.apply(CSS, query);
            const read = window.getComputedStyle;
            window.getComputedStyle = (element, pseudo) => element.localName === 'span' && element.parentElement === document.body && element.style.visibility === 'hidden'
                ? { fontSize: `${window.systemBody}px` }
                : read.call(window, element, pseudo);
            """);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString());

        // Glass sizes its letters alone, and smaller ones too.
        var isGlass = AppDesignSystems.Current.Key is "glass";
        var page = Page.Locator("html");
        await Expect(page).ToHaveCSSAsync(isGlass ? "--glass-text-scale" : "font-size", isGlass ? "1.3529" : "21.6464px");

        // Changed in the iPhone's settings meanwhile: larger, smaller than usual, an accessibility size, and the usual one.
        foreach (var (body, size, glassScale) in new[] { (19, "17.8816px", "1.1176"), (14, "16px", "0.8235"), (53, "21.6464px", "1.3529"), (17, "16px", "1.0000") })
        {
            await Page.EvaluateAsync("body => { window.systemBody = body; document.dispatchEvent(new Event('visibilitychange')); }", body);
            await Expect(page).ToHaveCSSAsync(isGlass ? "--glass-text-scale" : "font-size", isGlass ? glassScale : size);
        }
    }
}
