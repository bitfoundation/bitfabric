namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// The frame builds only what a window shows: the phone's bottom bar only on a phone, and a menu as it opens.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheFrameBuildsOnlyWhatShowsTests : AppPageTest
{
    [TestMethod]
    public async Task OnAWideWindow_TheBottomBar_Should_NotBeBuilt()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(1366, 800);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.Locator(".app-bottom-bar")).ToHaveCountAsync(0);

        await Page.SetViewportSizeAsync(390, 844);
        await Expect(Page.Locator(".app-bottom-bar")).ToBeVisibleAsync();
        await Expect(Page.Locator(".app-more-row")).ToHaveCountAsync(0);
    }
}
