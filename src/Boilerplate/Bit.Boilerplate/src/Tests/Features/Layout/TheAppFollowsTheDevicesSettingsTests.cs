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
}
