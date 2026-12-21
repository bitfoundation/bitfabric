//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Products;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Products;

/// <summary>
/// The store's product page: what the server has about the product, Buy within reach on a phone, the similar products
/// it leads to, and the not-found page for a product that isn't there.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ProductPageTests : AppPageTest
{
    [TestMethod]
    public async Task ProductPage_Should_ShowTheServersProduct_AndLeadToSimilarProducts()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var (product, categoryName) = await AddProductWithAPicture(server);

        // The picture is the one the server serves for this product, not the placeholder every product without one shows.
        var picture = TestImageFactory.Solid(TestImageFactory.Teal, 48, 48);
        await Page.RouteAsync($"**/Attachment/GetAttachment/{product.Id}/**", route => route.FulfillAsync(new() { ContentType = "image/png", BodyBytes = picture }));

        await Page.GotoAsync(new Uri(server.WebAppAddress, ProductUrl(product.ShortId)).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = product.Name, Level = 2, Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByText($"${product.Price.ToString("N2", CultureInfo.InvariantCulture)}", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Term).Filter(new() { HasText = AppStrings.Category })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Definition).Filter(new() { HasText = categoryName })).ToBeVisibleAsync();

        var productPicture = Page.GetByRole(AriaRole.Img, new() { Name = product.PrimaryImageAltText, Exact = true });
        await Expect(productPicture).ToHaveAttributeAsync("src", new Regex($"/GetAttachment/{product.Id}/"));
        await Expect(productPicture).ToHaveJSPropertyAsync("naturalWidth", 48);

        var similarProduct = Page.GetByRole(AriaRole.Region, new() { Name = AppStrings.SimilarProducts }).GetByRole(AriaRole.Link).First;
        var similarHref = await similarProduct.GetAttributeAsync("href");
        var similarShortId = int.Parse(Regex.Match(similarHref!, $@"{Regex.Escape(PageUrls.Product)}/(\d+)$").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.AreNotEqual(product.ShortId, similarShortId, "A similar product leads back to the product itself.");

        await similarProduct.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{Regex.Escape(PageUrls.Product)}/{similarShortId}$"));

        string? similarName;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            similarName = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Products.IgnoreQueryFilters()
                .Where(p => p.ShortId == similarShortId)
                .Select(p => p.Name)
                .FirstOrDefaultAsync(cancellationToken);
        }

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = similarName, Level = 2, Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>
    /// On a phone Buy stays at the bottom of the screen, clear of the bottom bar and the AI chat's button, wherever the
    /// page is scrolled to: a shopper reading the reviews buys without scrolling back up.
    /// </summary>
    [TestMethod]
    public async Task Buy_Should_StayInReach_OnAPhone()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var (product, _) = await AddProductWithAPicture(server);

        await Page.SetViewportSizeAsync(390, 844);
        await Page.GotoAsync(new Uri(server.WebAppAddress, ProductUrl(product.ShortId)).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var buy = Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Buy, Exact = true });

        foreach (var heading in new[] { AppStrings.ProductReviews, AppStrings.SimilarProducts })
        {
            await Page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true }).ScrollIntoViewIfNeededAsync();

            await Expect(buy).ToBeInViewportAsync(new() { Ratio = 1 });
            // A trial click fails when anything else would take the tap.
            await buy.ClickAsync(new() { Trial = true });
        }

        await buy.ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText })).ToBeVisibleAsync();
    }

    //#if (IsInsideProjectTemplate)
    // The template's own tree draws every module's shell side by side, which leaves the product's name out of view.
    /*
    //#endif
    /// <summary>
    /// The name shows once at a time: the bar at the top carries no title while the name heads the page, and shows it once
    /// the name has scrolled away under the bar, like a large title. The title under the bar scrolls away with the page, so
    /// it can't be the one that shows it.
    /// </summary>
    [TestMethod]
    [DataRow(390, 844, DisplayName = "Phone")]
    [DataRow(1366, 900, DisplayName = "Desktop")]
    public async Task TheProductsName_Should_MoveIntoTheTopBar_OnceItScrollsAway(int width, int height)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var (product, _) = await AddProductWithAPicture(server);

        await Page.SetViewportSizeAsync(width, height);
        await Page.GotoAsync(new Uri(server.WebAppAddress, ProductUrl(product.ShortId)).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var name = Page.GetByRole(AriaRole.Heading, new() { Name = product.Name, Level = 2, Exact = true });
        var pageTitle = Page.GetByRole(AriaRole.Heading, new() { Level = 1 });
        // A copy of the page's title for the eye; the page's own heading is the one read aloud.
        var barTitle = Page.Locator(".top-bar .app-bar-title");

        await Expect(name).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(pageTitle).ToHaveCSSAsync("opacity", "0");
        await Expect(barTitle).ToHaveCSSAsync("opacity", "0");

        // On a desktop the specifications sit beside the picture, in view from the start.
        await Page.GetByRole(AriaRole.Heading, new() { Name = AppStrings.SimilarProducts, Exact = true }).ScrollIntoViewIfNeededAsync();

        await Expect(name).Not.ToBeInViewportAsync();
        await Expect(barTitle).ToHaveTextAsync(product.Name!);
        await Expect(barTitle).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(barTitle).ToHaveCSSAsync("opacity", "1");
    }
    //#if (IsInsideProjectTemplate)
    */
    //#endif

    /// <summary>
    /// In Persian the app draws 0-9 as Persian digits (See _rtl-fonts.scss), which suits a price but not a name the store
    /// typed: "BMW X3 SAV" read "BMW X۳ SAV" on its page.
    /// </summary>
    [TestMethod]
    public async Task TheProductsName_Should_KeepTheDigitsItWasTypedWith_InPersian()
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("The app runs in one language only.");
        }

        var cancellationToken = TestContext.CancellationToken;
        const string name = "BMW X3 SAV";

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        int shortId;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            shortId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Products.IgnoreQueryFilters()
                //#if (multitenant == true)
                .Where(p => p.TenantId == TenantConfiguration.FallbackTenantId)
                //#endif
                .Where(p => p.Name == name)
                .Select(p => p.ShortId)
                .FirstAsync(cancellationToken);
        }

        await Page.GotoAsync(new Uri(server.WebAppAddress, $"fa-IR{PageUrls.Product}/{shortId}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = name, Level = 2, Exact = true });
        await Expect(heading).ToBeVisibleAsync();

        Assert.IsTrue(await heading.EvaluateAsync<bool>("element => element.closest('.app-latin-digits') !== null"), "The product's name isn't in app-latin-digits.");
        Assert.AreNotEqual(PersianDigitsFont, await FirstFont(heading), "The product's name is drawn with Persian digits.");
        Assert.AreNotEqual(PersianDigitsFont, await FirstFont(Page.GetByRole(AriaRole.Heading, new() { Level = 1 }).First), "The page's title draws the name with Persian digits.");
        Assert.AreNotEqual(PersianDigitsFont, await FirstFont(Page.Locator(".top-bar .app-bar-title").First), "The top bar's title, which shows the name once it scrolls away, draws it with Persian digits.");
        Assert.AreEqual(PersianDigitsFont, await FirstFont(Page.Locator(".info .price")), "The price no longer shows the page's own digits, so the page proves nothing.");
    }

    [TestMethod]
    public async Task AnUnknownProduct_Should_ShowTheNotFoundPage()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, ProductUrl(777777)).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.GetByText(AppStrings.NotFoundText)).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.BackToHome })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Buy, Exact = true })).ToHaveCountAsync(0);
    }

    /// <summary>
    /// A product of its own, in the sample catalogue's first category, so it has products of its category and similar ones.
    /// Its price and alt text are its own too: the other tests' products show up in its lists.
    /// </summary>
    private async Task<(Product Product, string CategoryName)> AddProductWithAPicture(AppTestServer server)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var category = await dbContext.Categories.IgnoreQueryFilters()
            //#if (multitenant == true)
            .Where(c => c.TenantId == TenantConfiguration.FallbackTenantId)
            //#endif
            .OrderBy(c => c.Name)
            .FirstAsync(cancellationToken);

        var name = $"Test car {Guid.NewGuid():N}"[..20];

        var product = new Product
        {
            Id = Guid.NewGuid(),
            ShortId = Random.Shared.Next(1_000_000, int.MaxValue),
            Name = name,
            Price = 40_000.50M + Random.Shared.Next(1, 10_000),
            CurrencyIso = "USD",
            CurrencySymbol = "$",
            DescriptionHTML = "<p>A car of the product page's tests.</p>",
            DescriptionText = "A car of the product page's tests.",
            CategoryId = category.Id,
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId,
            //#endif
            HasPrimaryImage = true,
            PrimaryImageAltText = $"{name} from the front",
            Version = 1
        };

        await dbContext.Products.AddAsync(product, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (product, category.Name!);
    }

    private static string ProductUrl(int shortId) => CultureInfoManager.InvariantGlobalization ? $"{PageUrls.Product}/{shortId}" : $"en-US{PageUrls.Product}/{shortId}";

    private const string PersianDigitsFont = "Vazirmatn FD Digits";

    /// <summary>The first font of the element's font-family, which draws 0-9 whenever it has them.</summary>
    private static async Task<string> FirstFont(ILocator element) =>
        (await element.EvaluateAsync<string>("element => getComputedStyle(element).fontFamily")).Split(',')[0].Trim().Trim('"', '\'');
}
