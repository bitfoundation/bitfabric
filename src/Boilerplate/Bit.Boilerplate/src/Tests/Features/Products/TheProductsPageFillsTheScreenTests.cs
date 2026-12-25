//+:cnd:noEmit
namespace Boilerplate.Tests.Features.Products;

[TestClass, TestCategory("UITest"), Retry(2)]
public class TheProductsPageFillsTheScreenTests : AppPageTest
{
    /// <summary>
    /// The products grid shows its rows between its toolbar and its pager, and a page opened after it is laid out the way it
    /// is on a visit of its own: the products page is kept alive, so it stays in the document while another one is open.
    /// </summary>
    [TestMethod]
    public async Task TheProductsPageFillsTheScreen()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await new TestUser(Guid.Empty, "willow-admin@bitfabric.co", "12345678").SignIn(Page, server);

        await Page.GoToInApp(PageUrls.About);
        var environment = Page.Locator(".app-info-card").GetByText(AppEnvironment.Current, new() { Exact = true });
        await Expect(environment).ToBeVisibleAsync();
        var onItsOwn = await environment.BoundingBoxAsync();

        await Page.GoToInApp(PageUrls.Products);
        var rows = Page.Locator(".products-grid").GetByRole(AriaRole.Rowheader);
        await Expect(rows.First).ToBeAttachedAsync();
        await rows.First.ScrollIntoViewIfNeededAsync();
        // In the viewport rather than visible, which a row that a grid without height hides still is.
        await Expect(rows.First).ToBeInViewportAsync();

        await Page.GoToInApp(PageUrls.About);
        await Expect(environment).ToBeVisibleAsync();
        var afterProducts = await environment.BoundingBoxAsync();

        Assert.AreEqual(onItsOwn!.Y, afterProducts!.Y, 1, "The products page, out of sight, still lays out the page opened after it.");
    }
}
