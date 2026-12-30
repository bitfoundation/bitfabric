namespace Boilerplate.Tests.Features.Layout;

[TestClass, TestCategory("UITest"), Retry(2)]
public class TheMainElementTests : AppPageTest
{
    /// <summary>A screen reader's jump to the main content passes the header, the menus and the phone's bottom bar.</summary>
    [TestMethod]
    public async Task TheMainElement_Should_HoldThePageWithoutTheHeaderAndTheMenus()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(390, 844);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.Locator(".app-bottom-bar")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Main)).ToHaveCountAsync(1);
        await Expect(Page.GetByRole(AriaRole.Main).Locator(".app-info-card")).ToBeVisibleAsync();
        await Expect(Page.Locator("main").Locator("header, nav, .app-menu, .app-bottom-bar")).ToHaveCountAsync(0);
    }
}
