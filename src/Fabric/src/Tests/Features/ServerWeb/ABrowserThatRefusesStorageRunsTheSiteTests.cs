using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.ServerWeb;

/// <summary>
/// A browser that blocks the site's data throws whenever its storage is read, which Blazor Auto does to choose where a visit
/// runs: landing.js gives the page a storage of its own there, that lasts as long as the page.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ABrowserThatRefusesStorageRunsTheSiteTests : AppPageTest
{
    [TestMethod]
    public async Task ABrowserThatRefusesStorageRunsTheSite()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
        }).Start(TestContext.CancellationToken);

        await Page.AddInitScriptAsync("""
            for (const name of ['localStorage', 'sessionStorage']) {
                Object.defineProperty(window, name, { configurable: true, get() { throw new DOMException('Access is denied for this document.', 'SecurityError'); } });
            }
            """);

        await Page.GotoAsync(new Uri(server.Address, LandingRoutes.About).ToString());
        await Page.WaitForBlazorInteractive();

        var theme = Page.Locator(".lp-theme-toggle:visible").First;
        var title = await theme.GetAttributeAsync("title");
        Assert.IsNotNull(title);
        await theme.ClickAsync();
        await Expect(theme).Not.ToHaveAttributeAsync("title", title);
    }
}
