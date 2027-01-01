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

    /// <summary>The form goes back to the address the menu opens the list at, whose page is kept.</summary>
    [TestMethod]
    public async Task TheList_Should_StayOnItsPage_WhileAProductIsEdited()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await new TestUser(Guid.Empty, "willow-admin@bitfabric.co", "12345678").SignIn(Page, server);

        var culture = CultureInfoManager.InvariantGlobalization ? null : CultureInfoManager.DefaultCulture.Name;
        await Page.GoToInApp(PageUrls.Products, culture);

        var grid = Page.Locator(".products-grid:visible");
        await grid.GetByRole(AriaRole.Button, new() { Name = AppStrings.DataGridNextPageLabel, Exact = true }).ClickAsync();
        var secondPage = grid.GetByText(new Regex("^Page 2 of ")).Last; // The first says it to a screen reader.
        await Expect(secondPage).ToBeVisibleAsync();

        await grid.GetByRole(AriaRole.Link, new() { NameRegex = new($"^{AppStrings.Edit}: ") }).First.ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Cancel, Exact = true }).ClickAsync();

        await Expect(secondPage).ToBeVisibleAsync();
    }
}
