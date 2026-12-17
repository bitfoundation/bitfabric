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
/// The store's home page is the store's own catalog: the newest products in the spotlight, those with a picture first, the categories that hold
/// products, and the products a page at a time by name, narrowed by a category or a search, each card opening its
/// product's page. The category and the search are in the address, so a link opens the store at them. The spotlight's
/// arrows sit beside its dots, never over a product's picture, on a desktop and on a phone.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheStoreHomeShowsTheCatalogTests : AppPageTest
{
    [TestMethod]
    public async Task TheStoreHome_Should_ShowTheServersProductsAndCategories()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        int storeSize;
        string[] firstPage, twoPages, newest;
        (Guid Id, string Name, string[] FirstPage, int Count) category;
        (string Name, int ShortId) searchedFor;
        string[] categoryNames;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            storeSize = await StoreProducts(dbContext).CountAsync(cancellationToken);
            twoPages = await StoreProducts(dbContext).OrderBy(p => p.Name).Take(2 * ProductsSection.PageSize).Select(p => p.Name!).ToArrayAsync(cancellationToken);
            firstPage = twoPages[..ProductsSection.PageSize];
            // The oldest product gets a picture, so it leads the spotlight ahead of the newer ones without one.
            var oldest = await StoreProducts(dbContext).OrderBy(p => p.ShortId).Select(p => p.Id).FirstAsync(cancellationToken);
            await StoreProducts(dbContext).Where(p => p.Id == oldest).ExecuteUpdateAsync(s => s.SetProperty(p => p.HasPrimaryImage, true), cancellationToken);
            newest = await StoreProducts(dbContext).OrderByDescending(p => p.HasPrimaryImage).ThenByDescending(p => p.ShortId).Take(6).Select(p => p.Name!).ToArrayAsync(cancellationToken);
            categoryNames = await StoreCategories(dbContext).Where(c => c.Products.Any()).OrderBy(c => c.Name).Select(c => c.Name!).ToArrayAsync(cancellationToken);

            // The last category, whose products are none of the first page's, so the grid visibly changes.
            var last = categoryNames[^1];
            category = (await StoreCategories(dbContext).Where(c => c.Name == last).Select(c => c.Id).SingleAsync(cancellationToken),
                        last,
                        await StoreProducts(dbContext).Where(p => p.Category!.Name == last).OrderBy(p => p.Name).Take(ProductsSection.PageSize).Select(p => p.Name!).ToArrayAsync(cancellationToken),
                        await StoreProducts(dbContext).CountAsync(p => p.Category!.Name == last, cancellationToken));

            var lastByName = await StoreProducts(dbContext).OrderByDescending(p => p.Name).FirstAsync(cancellationToken);
            searchedFor = (lastByName.Name!, lastByName.ShortId);
        }

        Assert.IsGreaterThan(ProductsSection.PageSize, storeSize, "The store has a page of products or fewer, so paging and narrowing them down prove nothing.");
        Assert.IsGreaterThan(1, categoryNames.Length, "The store has one category or none, so choosing one proves nothing.");

        await Page.SetViewportSizeAsync(1366, 900);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Home).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        // ---- The server's products, a page of them by name and the next on Show more, and the categories that hold products ----
        var allProducts = Page.GetByRole(AriaRole.Region, new() { Name = AppStrings.StoreAllProducts, Exact = true });
        await Expect(ProductNames(allProducts)).ToHaveTextAsync(firstPage);

        await allProducts.GetByRole(AriaRole.Button, new() { Name = AppStrings.StoreShowMore, Exact = true }).ClickAsync();
        await Expect(ProductNames(allProducts)).ToHaveTextAsync(twoPages);

        var categories = Page.GetByRole(AriaRole.Group, new() { Name = AppStrings.StoreShopByCategory, Exact = true }).GetByRole(AriaRole.Button);
        await Expect(categories).ToHaveTextAsync([AppStrings.All, .. categoryNames]);

        // ---- The newest products in the spotlight, those with a picture first, its arrows clear of their pictures ----
        var spotlight = Page.Locator(".spotlight");
        await Expect(ProductNames(spotlight)).ToHaveTextAsync(newest);
        await AssertTheArrowsAreClearOfThePictures(spotlight);

        // ---- A category narrows the products down to its own, and is in the address without a step for Back ----
        var steps = await Page.EvaluateAsync<int>("history.length");
        await categories.Filter(new() { HasText = category.Name }).ClickAsync();

        var categorysProducts = Page.GetByRole(AriaRole.Region, new() { Name = category.Name, Exact = true });
        await Expect(ProductNames(categorysProducts)).ToHaveTextAsync(category.FirstPage);
        await Expect(categorysProducts).ToContainTextAsync(category.Count is 1 ? AppStrings.StoreOneProduct : string.Format(AppStrings.StoreProductsCount, category.Count));
        await Expect(Page).ToHaveURLAsync(new Regex($"[?&]{HomePage.CategoryQueryKey}={category.Id}(&|$)", RegexOptions.IgnoreCase));
        Assert.AreEqual(steps, await Page.EvaluateAsync<int>("history.length"), "Picking a category adds a step to Back.");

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
        await Expect(Page.GetByText(searchedFor.Name, new() { Exact = true }).First).ToBeVisibleAsync();

        // ---- On a phone, too, the arrows are clear of the pictures ----
        await Page.SetViewportSizeAsync(390, 844);
        await Page.GoBackAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(ProductNames(spotlight)).ToHaveTextAsync(newest);
        await AssertTheArrowsAreClearOfThePictures(spotlight);
    }

    /// <summary>
    /// The product page's breadcrumb links to its category as <c>/?category={id}</c>: the address opens the store at that
    /// category, prerendered and scrolled to its products, and one with a search in it opens at the search's results.
    /// </summary>
    [TestMethod]
    public async Task TheStoreHome_Should_OpenAtTheCategoryAndTheSearchInItsAddress()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        (Guid Id, string Name, string[] FirstPage) category;
        string searchedFor;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var last = await StoreCategories(dbContext).Where(c => c.Products.Any()).OrderByDescending(c => c.Name).Select(c => new { c.Id, c.Name }).FirstAsync(cancellationToken);
            category = (last.Id, last.Name!,
                        await StoreProducts(dbContext).Where(p => p.CategoryId == last.Id).OrderBy(p => p.Name).Take(ProductsSection.PageSize).Select(p => p.Name!).ToArrayAsync(cancellationToken));
            searchedFor = await StoreProducts(dbContext).OrderByDescending(p => p.Name).Select(p => p.Name!).FirstAsync(cancellationToken);
        }

        await Page.SetViewportSizeAsync(1366, 900);
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Home}?{HomePage.CategoryQueryKey}={category.Id}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var categorysProducts = Page.GetByRole(AriaRole.Region, new() { Name = category.Name, Exact = true });
        await Expect(ProductNames(categorysProducts)).ToHaveTextAsync(category.FirstPage);
        await Expect(categorysProducts.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToBeInViewportAsync();

        var categories = Page.GetByRole(AriaRole.Group, new() { Name = AppStrings.StoreShopByCategory, Exact = true });
        await Expect(categories.GetByRole(AriaRole.Button, new() { Name = category.Name, Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(categories.GetByRole(AriaRole.Button, new() { Name = AppStrings.All, Exact = true })).ToHaveAttributeAsync("aria-pressed", "false");

        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Home}?{HomePage.SearchQueryKey}={Uri.EscapeDataString(searchedFor)}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var results = Page.GetByRole(AriaRole.Region, new() { Name = string.Format(AppStrings.StoreSearchResults, searchedFor), Exact = true });
        await Expect(ProductNames(results).Filter(new() { HasText = searchedFor })).ToHaveCountAsync(1);
        await Expect(Page.GetByRole(AriaRole.Searchbox, new() { Name = AppStrings.SearchProducts, Exact = true })).ToHaveValueAsync(searchedFor);
    }

    /// <summary>
    /// In Persian the app draws 0-9 as Persian digits (See _rtl-fonts.scss), which suits a price but not a name the store
    /// typed: "BMW X3 SAV" read "BMW X۳ SAV" on its card.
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

        await Page.SetViewportSizeAsync(1366, 900);
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{Persian.Name}{PageUrls.Home}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var allProducts = Page.GetByRole(AriaRole.Region, new() { Name = InPersian(nameof(AppStrings.StoreAllProducts)), Exact = true });
        var card = allProducts.GetByRole(AriaRole.Listitem).Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = "BMW X3 SAV", Level = 3, Exact = true }) });
        var name = card.GetByRole(AriaRole.Heading);
        var price = card.GetByRole(AriaRole.Paragraph);
        var category = Page.GetByRole(AriaRole.Group, new() { Name = InPersian(nameof(AppStrings.StoreShopByCategory)), Exact = true })
                           .GetByRole(AriaRole.Button, new() { Name = "BMW", Exact = true });

        await AssertDrawnAsTyped(name);
        await AssertDrawnAsTyped(category);
        Assert.AreEqual(PersianDigitsFont, await FirstFont(price), "The price no longer shows the page's own digits, so the page proves nothing.");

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

    /// <summary>The names on the product cards in <paramref name="scope"/>, those of the spotlight's other slides with them.</summary>
    private static ILocator ProductNames(ILocator scope) => scope.GetByRole(AriaRole.Heading, new() { Level = 3, IncludeHidden = true });

    /// <summary>
    /// Every product's picture in the spotlight against both arrows, before and after moving to the next product: the
    /// previous arrow stays out of the way on the first product, so the second is where it shows.
    /// </summary>
    private async Task AssertTheArrowsAreClearOfThePictures(ILocator spotlight)
    {
        var next = spotlight.GetByRole(AriaRole.Button, new() { Name = "Next slide", Exact = true });

        await AssertClear();
        await next.ClickAsync();
        await AssertClear();

        async Task AssertClear()
        {
            var overlaps = await spotlight.EvaluateAsync<string[]>("""
                spotlight => {
                    const box = element => element.getBoundingClientRect();
                    const overlap = (a, b) => a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom;
                    const pictures = [...spotlight.querySelectorAll('img')].map(box).filter(r => r.width > 0 && r.height > 0);
                    const arrows = [...spotlight.querySelectorAll('button')].filter(b => /^(Next|Previous) slide$/.test(b.getAttribute('aria-label')));
                    return arrows.filter(arrow => pictures.some(picture => overlap(box(arrow), picture))).map(arrow => arrow.getAttribute('aria-label'));
                }
                """);

            Assert.IsEmpty(overlaps, $"In the spotlight, {string.Join(" and ", overlaps)} sits on a product's picture.");
        }
    }

    /// <summary>What an anonymous visitor's store holds: the host's store where there are stores.</summary>
    private static IQueryable<Product> StoreProducts(AppDbContext dbContext)
    {
        //#if (multitenant == true)
        return dbContext.Products.IgnoreQueryFilters().Where(p => p.TenantId == TenantConfiguration.FallbackTenantId);
        //#else
        return dbContext.Products.IgnoreQueryFilters();
        //#endif
    }

    /// <inheritdoc cref="StoreProducts(AppDbContext)"/>
    private static IQueryable<Category> StoreCategories(AppDbContext dbContext)
    {
        //#if (multitenant == true)
        return dbContext.Categories.IgnoreQueryFilters().Where(c => c.TenantId == TenantConfiguration.FallbackTenantId);
        //#else
        return dbContext.Categories.IgnoreQueryFilters();
        //#endif
    }
}
