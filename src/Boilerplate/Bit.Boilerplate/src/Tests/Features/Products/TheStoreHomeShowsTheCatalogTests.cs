//+:cnd:noEmit
using System.Web;
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Server.Api.Features.Categories;
using Boilerplate.Client.Core.Components.Pages.Home;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Products;

/// <summary>
/// The store's home page is the store's own catalog: the products an admin features, the categories that hold products, and
/// the products, the newest first or in the order the shopper picks, a page more as they scroll, narrowed by a category or a
/// search, each card opening its product's page. The category, the search and the order are in the address, so a link opens
/// the store at them.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheStoreHomeShowsTheCatalogTests : AppPageTest
{
    // DoNotParallelize: other tests add products and categories to this store meanwhile, in the same database.
    [TestMethod, DoNotParallelize]
    public async Task TheStoreHome_Should_ShowTheServersProductsAndCategories()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        int storeSize;
        string[] featured, firstPage, twoPages, cheapest;
        (Guid Id, string Name, string[] FirstPage, int Count) category;
        (string Name, int ShortId) searchedFor;
        string[] categoryNames;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            storeSize = await StoreProducts(dbContext).CountAsync(cancellationToken);
            featured = await StoreProducts(dbContext).Where(p => p.IsFeatured).OrderByDescending(p => p.CreatedOn).Take(5).Select(p => p.Name!).ToArrayAsync(cancellationToken);
            twoPages = await StoreProducts(dbContext).OrderByDescending(p => p.CreatedOn).ThenBy(p => p.ShortId).Take(2 * ProductsSection.PageSize).Select(p => p.Name!).ToArrayAsync(cancellationToken);
            firstPage = twoPages[..ProductsSection.PageSize];
            cheapest = await StoreProducts(dbContext).OrderBy(p => p.Price).ThenBy(p => p.ShortId).Take(ProductsSection.PageSize).Select(p => p.Name!).ToArrayAsync(cancellationToken);
            categoryNames = await StoreCategories(dbContext).OrderBy(c => c.Name).Select(c => c.Name!).ToArrayAsync(cancellationToken);

            // Not the first category, which the other tests add products to.
            var last = categoryNames[^1];
            category = (await StoreCategories(dbContext).Where(c => c.Name == last).Select(c => c.Id).SingleAsync(cancellationToken),
                        last,
                        await StoreProducts(dbContext).Where(p => p.Category!.Name == last).OrderByDescending(p => p.CreatedOn).ThenBy(p => p.ShortId).Take(ProductsSection.PageSize).Select(p => p.Name!).ToArrayAsync(cancellationToken),
                        await StoreProducts(dbContext).CountAsync(p => p.Category!.Name == last, cancellationToken));

            var lastByName = await StoreProducts(dbContext).OrderByDescending(p => p.Name).FirstAsync(cancellationToken);
            searchedFor = (lastByName.Name!, lastByName.ShortId);
        }

        Assert.IsGreaterThan(ProductsSection.PageSize, storeSize, "The store has a page of products or fewer, so paging and narrowing them down prove nothing.");
        Assert.IsGreaterThan(1, categoryNames.Length, "The store has one category or none, so choosing one proves nothing.");

        await Page.SetViewportSizeAsync(1366, 900);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Home).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        // ---- The products an admin features at the top, each opening its page ----
        var tiles = Page.GetByRole(AriaRole.Region, new() { Name = AppStrings.StoreFeaturedProducts, Exact = true }).GetByRole(AriaRole.Link);
        await Expect(tiles).ToHaveCountAsync(5);

        foreach (var name in featured)
        {
            await Expect(tiles.Filter(new() { HasText = name })).ToHaveAttributeAsync("href", new Regex($@"{Regex.Escape(PageUrls.Product)}/\d+$"));
        }

        // ---- The server's products, the newest first, the next page as the shopper scrolls, and the categories that hold products ----
        var allProducts = Page.GetByRole(AriaRole.Region, new() { Name = AppStrings.StoreAllProducts, Exact = true });
        await Expect(ProductNames(allProducts)).ToHaveTextAsync(firstPage);

        await ProductNames(allProducts).Last.ScrollIntoViewIfNeededAsync();
        await Expect(ProductNames(allProducts)).ToHaveTextAsync(twoPages);

        var categories = Page.GetByRole(AriaRole.Group, new() { Name = AppStrings.StoreShopByCategory, Exact = true }).GetByRole(AriaRole.Link);
        await Expect(categories).ToHaveTextAsync([AppStrings.All, .. categoryNames]);

        // ---- Another order, in the address too ----
        await allProducts.GetByRole(AriaRole.Combobox, new() { Name = AppStrings.StoreProductsOrder }).ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = AppStrings.StoreLowestPriceFirst, Exact = true }).ClickAsync();
        await Expect(ProductNames(allProducts).First).ToHaveTextAsync(cheapest[0]);
        Assert.AreSequenceEqual(cheapest, (await ProductNames(allProducts).AllTextContentsAsync()).Take(cheapest.Length).Select(name => name.Trim()));
        await Expect(Page).ToHaveURLAsync(new Regex($"[?&]{HomePage.SortQueryKey}="));

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Home).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        // ---- A category narrows the products down to its own, is in the address, and Back brings every product again ----
        await categories.Filter(new() { HasText = category.Name }).ClickAsync();

        var categorysProducts = Page.GetByRole(AriaRole.Region, new() { Name = category.Name, Exact = true });
        await Expect(ProductNames(categorysProducts)).ToHaveTextAsync(category.FirstPage);
        await Expect(categorysProducts).ToContainTextAsync(category.Count is 1 ? AppStrings.StoreOneProduct : string.Format(AppStrings.StoreProductsCount, category.Count));
        await Expect(Page).ToHaveURLAsync(new Regex($"[?&]{HomePage.CategoryQueryKey}={category.Id}(&|$)", RegexOptions.IgnoreCase));

        await Page.GoBackAsync();
        await Expect(ProductNames(allProducts)).ToHaveTextAsync(firstPage);
        await Page.GoForwardAsync();
        await Expect(ProductNames(categorysProducts)).ToHaveTextAsync(category.FirstPage);

        // ---- A search from the top of the page finds the product in the whole store ----
        var searchBox = Page.GetByRole(AriaRole.Searchbox, new() { Name = AppStrings.SearchProducts, Exact = true });
        await searchBox.FillAsync(searchedFor.Name);
        await searchBox.PressAsync("Enter");

        var results = Page.GetByRole(AriaRole.Region, new() { Name = string.Format(AppStrings.StoreSearchResults, searchedFor.Name), Exact = true });
        await Expect(ProductNames(results).Filter(new() { HasText = searchedFor.Name })).ToHaveCountAsync(1);
        await Expect(Page).ToHaveURLAsync(new Regex($"[?&]{HomePage.SearchQueryKey}="));
        Assert.AreEqual(searchedFor.Name, HttpUtility.ParseQueryString(new Uri(Page.Url).Query)[HomePage.SearchQueryKey]);
        Assert.IsNull(HttpUtility.ParseQueryString(new Uri(Page.Url).Query)[HomePage.CategoryQueryKey], "A search from the top of the page stays in the category picked before it.");

        // ---- A product's card opens its page ----
        await results.GetByRole(AriaRole.Link, new() { Name = searchedFor.Name, Exact = true }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($@"{Regex.Escape(PageUrls.Product)}/{searchedFor.ShortId}(/|\?|$)"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = searchedFor.Name, Level = 2, Exact = true })).ToBeVisibleAsync();

        // ---- An address naming a category, as a product page's breadcrumb does, or a search opens the store at it ----
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Home}?{HomePage.CategoryQueryKey}={category.Id}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(ProductNames(categorysProducts)).ToHaveTextAsync(category.FirstPage);
        //#if (IsInsideProjectTemplate == true)
        // The template's own tree has every module's home on the page, and what they load above the store pushes it down again.
        /*
        //#endif
        await Expect(categorysProducts.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToBeInViewportAsync();
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif

        await Expect(categories.And(Page.Locator("[aria-current=true]"))).ToHaveTextAsync([category.Name]);

        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Home}?{HomePage.SearchQueryKey}={Uri.EscapeDataString(searchedFor.Name)}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(ProductNames(results).Filter(new() { HasText = searchedFor.Name })).ToHaveCountAsync(1);
        await Expect(searchBox).ToHaveValueAsync(searchedFor.Name);

        // ---- An old link to a category the store no longer has shows every product ----
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Home}?{HomePage.CategoryQueryKey}={Guid.NewGuid()}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(ProductNames(allProducts)).ToHaveTextAsync(firstPage);
    }

    /// <summary>On a slow connection the store is there to read well before the app starts: its search box, categories and Shop now work already.</summary>
    [TestMethod]
    public async Task TheStoreHome_Should_WorkBeforeTheAppStarts()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            // A kept page is sent whole, while the parts a streamed one sends later need Blazor's script.
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
        }).Start(cancellationToken);

        (Guid Id, string Name) category;
        string searchedFor;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var last = await StoreCategories(dbContext).OrderByDescending(c => c.Name).FirstAsync(cancellationToken);
            category = (last.Id, last.Name!);
            searchedFor = await StoreProducts(dbContext).OrderByDescending(p => p.Name).Select(p => p.Name!).FirstAsync(cancellationToken);
        }

        await Page.RouteAsync(new Regex(@"/_framework/.*blazor\.web.*\.js"), route => route.AbortAsync());

        var home = new Uri(server.WebAppAddress, PageUrls.Home).ToString();
        await Page.GotoAsync(home);
        await Page.GetByRole(AriaRole.Link, new() { Name = category.Name, Exact = true }).First.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"[?&]{HomePage.CategoryQueryKey}={category.Id}(&|$)", RegexOptions.IgnoreCase));
        await Expect(Page.GetByRole(AriaRole.Region, new() { Name = category.Name, Exact = true }).GetByRole(AriaRole.Article).First).ToBeVisibleAsync();

        await Page.GotoAsync(home);
        var searchBox = Page.GetByRole(AriaRole.Searchbox, new() { Name = AppStrings.SearchProducts, Exact = true });
        await searchBox.FillAsync(searchedFor);
        await searchBox.PressAsync("Enter");
        await Expect(Page.GetByRole(AriaRole.Region, new() { Name = string.Format(AppStrings.StoreSearchResults, searchedFor), Exact = true }).GetByRole(AriaRole.Article).First).ToBeVisibleAsync();

        await Page.GotoAsync(home);
        await Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.StoreShopNow, Exact = true }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{Regex.Escape(PageUrls.Home)}#{ProductsSection.ElementId}$"));
    }

    /// <summary>
    /// In Persian the app draws 0-9 as Persian digits (See _rtl-fonts.scss), which suits a price but not a name the store
    /// typed: "Lamp A19" reads "Lamp A۱۹" on its card and on its page.
    /// </summary>
    [TestMethod]
    public async Task ProductAndCategoryNames_Should_KeepTheDigitsTheyWereTypedWith_InPersian()
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("The app runs in one language only.");
        }

        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var productName = $"Lamp A19 {Guid.NewGuid():N}"[..20];
        string categoryName;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var firstCategory = await StoreCategories(dbContext).OrderBy(c => c.Name).FirstAsync(cancellationToken);
            categoryName = firstCategory.Name!;

            await dbContext.Products.AddAsync(new()
            {
                Id = Guid.NewGuid(),
                ShortId = Random.Shared.Next(1_000_000, int.MaxValue),
                Name = productName,
                Price = 1_234M,
                CategoryId = firstCategory.Id,
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await Page.SetViewportSizeAsync(1366, 900);
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{Persian.Name}{PageUrls.Home}?{HomePage.SearchQueryKey}={Uri.EscapeDataString(productName)}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var results = Page.GetByRole(AriaRole.Region, new() { Name = string.Format(InPersian(nameof(AppStrings.StoreSearchResults)), productName), Exact = true });
        var card = results.GetByRole(AriaRole.Article);
        var name = card.GetByRole(AriaRole.Heading);
        var price = card.Locator(".prices").GetByText(new Regex("1.?234"));
        var category = Page.GetByRole(AriaRole.Group, new() { Name = InPersian(nameof(AppStrings.StoreShopByCategory)), Exact = true })
                           .GetByRole(AriaRole.Link, new() { Name = categoryName, Exact = true }).Locator(".category-name");

        await AssertDrawnAsTyped(name);
        await AssertDrawnAsTyped(category);
        Assert.AreEqual(PersianDigitsFont, await FirstFont(price), "The price no longer shows the page's own digits, so the page proves nothing.");

        // ---- The product's page: its name, the page's title and the top bar's, which shows the name once it scrolls away ----
        await results.GetByRole(AriaRole.Link, new() { Name = productName, Exact = true }).ClickAsync();

        await AssertDrawnAsTyped(Page.GetByRole(AriaRole.Heading, new() { Name = productName, Level = 2, Exact = true }));
        Assert.AreNotEqual(PersianDigitsFont, await FirstFont(Page.GetByRole(AriaRole.Heading, new() { Level = 1 }).First), "The page's title draws the name with Persian digits.");
        Assert.AreNotEqual(PersianDigitsFont, await FirstFont(Page.Locator(".top-bar .app-bar-title").First), "The top bar's title draws the name with Persian digits.");
        Assert.AreEqual(PersianDigitsFont, await FirstFont(Page.Locator(".details .price")), "The product page's price no longer shows the page's own digits, so the page proves nothing.");

        async Task AssertDrawnAsTyped(ILocator text)
        {
            await Expect(text).ToBeVisibleAsync();
            Assert.IsTrue(await text.EvaluateAsync<bool>("element => element.closest('.app-latin-digits') !== null"), $"\"{await text.TextContentAsync()}\" isn't in app-latin-digits.");
            Assert.AreNotEqual(PersianDigitsFont, await FirstFont(text), $"\"{await text.TextContentAsync()}\" is drawn with Persian digits.");
        }
    }

    private const string PersianDigitsFont = "Vazirmatn FD Digits";

    private static readonly CultureInfo Persian = CultureInfo.GetCultureInfo("fa-IR");

    private static string InPersian(string key) => AppStrings.ResourceManager.GetString(key, Persian)!;

    /// <summary>The first font of the element's font-family, which draws 0-9 whenever it has them.</summary>
    private static async Task<string> FirstFont(ILocator element) =>
        (await element.EvaluateAsync<string>("element => getComputedStyle(element).fontFamily")).Split(',')[0].Trim().Trim('"', '\'');

    /// <summary>The names on the product cards in <paramref name="scope"/>.</summary>
    private static ILocator ProductNames(ILocator scope) => scope.GetByRole(AriaRole.Heading, new() { Level = 3 });

    /// <summary>What an anonymous visitor's store holds, published only: the host's store where there are stores.</summary>
    private static IQueryable<Product> StoreProducts(AppDbContext dbContext)
    {
        //#if (multitenant == true)
        return dbContext.Products.IgnoreQueryFilters().Where(p => p.IsPublished && p.TenantId == TenantConfiguration.FallbackTenantId);
        //#else
        return dbContext.Products.IgnoreQueryFilters().Where(p => p.IsPublished);
        //#endif
    }

    /// <inheritdoc cref="StoreProducts(AppDbContext)"/>
    private static IQueryable<Category> StoreCategories(AppDbContext dbContext)
    {
        //#if (multitenant == true)
        return dbContext.Categories.IgnoreQueryFilters().Where(c => c.Products.Any(p => p.IsPublished) && c.TenantId == TenantConfiguration.FallbackTenantId);
        //#else
        return dbContext.Categories.IgnoreQueryFilters().Where(c => c.Products.Any(p => p.IsPublished));
        //#endif
    }
}
