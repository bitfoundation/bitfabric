//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Shared.Features.Products;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Products;

/// <summary>
/// The store's product page: what the server has about the product, its pictures and what shoppers think of it included,
/// the similar products it leads to, and the not-found page for a product that isn't there.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ProductPageTests : AppPageTest
{
    private const string ApprovedReview = "Bright enough to read by, and warm enough for the evening.";
    private const string PendingReview = "Nobody at the store has read this one yet.";

    [TestMethod]
    public async Task ProductPage_Should_ShowTheServersProduct_AndLeadToSimilarOnes()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var (product, categoryName) = await AddProductWithPictures(server);

        // The pictures are the ones the server serves for this product, not the placeholder every product without one shows.
        var picture = TestImageFactory.Solid(TestImageFactory.Teal, 48, 48);

        foreach (var image in product.Images)
        {
            await Page.RouteAsync($"**/Attachment/GetAttachment/{image.Id}/**", route => route.FulfillAsync(new() { ContentType = "image/png", BodyBytes = picture }));
        }

        await Page.GotoAsync(new Uri(server.WebAppAddress, ProductUrl(product.ShortId)).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = product.Name, Level = 2, Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByText($"${product.Price.ToString("N2", CultureInfo.InvariantCulture)}", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Term).Filter(new() { HasText = AppStrings.Category })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Definition).Filter(new() { HasText = categoryName })).ToBeVisibleAsync();

        await Expect(Page.GetByRole(AriaRole.Listitem).Filter(new() { HasText = product.Highlights[0] })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Term).Filter(new() { HasText = product.Specifications[0].Name })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Definition).Filter(new() { HasText = product.Specifications[0].Value })).ToBeVisibleAsync();
        await Expect(Page.GetByText(string.Format(AppStrings.ProductOnlyFewLeft, product.StockQuantity))).ToBeVisibleAsync();

        foreach (var image in product.Images)
        {
            await Page.GetByRole(AriaRole.Button, new() { Name = image.AltText, Exact = true }).ClickAsync();

            var shownPicture = Page.Locator($".slides img[alt='{image.AltText}']");
            await Expect(shownPicture).ToBeInViewportAsync();
            await Expect(shownPicture).ToHaveAttributeAsync("src", new Regex($"/GetAttachment/{image.Id}/"));
            await Expect(shownPicture).ToHaveJSPropertyAsync("naturalWidth", 48);
        }

        // ---- Over the whole screen, a picture leads to the next one and back ----
        var (firstPicture, lastPicture) = (product.Images[0].AltText!, product.Images[^1].AltText!);
        await Page.GetByRole(AriaRole.Button, new() { Name = string.Format(AppStrings.ProductPictureSeeLarger, lastPicture), Exact = true }).ClickAsync();

        var viewer = Page.GetByRole(AriaRole.Dialog, new() { Name = AppStrings.ProductPictures, Exact = true });
        await Expect(viewer.GetByAltText(lastPicture, new() { Exact = true })).ToBeVisibleAsync();

        await viewer.GetByRole(AriaRole.Button, new() { Name = AppStrings.ProductNextPicture, Exact = true }).ClickAsync();
        await Expect(viewer.GetByAltText(firstPicture, new() { Exact = true })).ToBeVisibleAsync();

        await viewer.GetByRole(AriaRole.Button, new() { Name = AppStrings.ProductPreviousPicture, Exact = true }).ClickAsync();
        await Expect(viewer.GetByAltText(lastPicture, new() { Exact = true })).ToBeVisibleAsync();

        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(viewer.GetByAltText(firstPicture, new() { Exact = true })).ToBeVisibleAsync();

        await viewer.GetByRole(AriaRole.Button, new() { Name = AppStrings.Close, Exact = true }).ClickAsync();
        await Expect(viewer).ToBeHiddenAsync();

        // ---- What shoppers think of it: a visitor's stars count at once, and only the approved review shows ----
        var reviews = Page.GetByRole(AriaRole.Region, new() { Name = AppStrings.ProductReviews, Exact = true });

        await Expect(reviews.GetByText(ApprovedReview)).ToBeVisibleAsync();
        await Expect(reviews.GetByText(PendingReview)).ToHaveCountAsync(0);

        // A wrong star is changed by pressing the right one, and the shopper still counts once.
        await reviews.Locator(".rate-stars").GetByRole(AriaRole.Radio).Nth(1).ClickAsync();
        await Expect(reviews.GetByText(AppStrings.ProductThanksForRating)).ToBeVisibleAsync();
        await reviews.Locator(".rate-stars").GetByRole(AriaRole.Radio).Nth(4).ClickAsync();
        await Expect(reviews.Locator(".average").GetByText(5.ToString("0.0", CultureInfo.CurrentCulture), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(reviews.GetByText(AppStrings.ProductOneRating)).ToBeVisibleAsync();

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

        // ---- A number no product has shows the not-found page ----
        await Page.GotoAsync(new Uri(server.WebAppAddress, ProductUrl(777777)).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.GetByText(AppStrings.NotFoundText)).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.BackToHome })).ToBeVisibleAsync();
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

        var (product, _) = await AddProductWithPictures(server);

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
    /// A product of its own, in the sample catalogue's first category, so it has products of its category and similar ones.
    /// Its price and alt texts are its own too: the other tests' products show up in its lists.
    /// </summary>
    /// <summary>A link opens the product as the app's first page, so there is no page of the store before it.</summary>
    [TestMethod]
    public async Task TheBackButton_Should_LeadHome_WhenTheProductWasOpenedFirst()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        var (product, _) = await AddProductWithPictures(server);

        await Page.GotoAsync(new Uri(server.WebAppAddress, ProductUrl(product.ShortId)).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Back, Exact = true }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Uri(server.WebAppAddress, CultureInfoManager.GetCurrentCultureUrl(PageUrls.Home)).ToString());
    }

    private async Task<(Product Product, string CategoryName)> AddProductWithPictures(AppTestServer server)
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

        var name = $"Test lamp {Guid.NewGuid():N}"[..20];

        var product = new Product
        {
            Id = Guid.NewGuid(),
            ShortId = Random.Shared.Next(1_000_000, int.MaxValue),
            Name = name,
            Price = 40_000.50M + Random.Shared.Next(1, 10_000),
            CurrencyIso = "USD",
            CurrencySymbol = "$",
            DescriptionHTML = "<p>A lamp of the product page's tests.</p>",
            DescriptionText = "A lamp of the product page's tests.",
            CategoryId = category.Id,
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId,
            //#endif
            StockQuantity = 3,
            Highlights = [$"{name} dims without a sound"],
            Specifications = [new() { Name = "Bulb", Value = $"LED of {name}" }],
            Version = 1
        };

        foreach (var (order, view) in new[] { "front", "side" }.Index())
        {
            product.Images.Add(new()
            {
                Id = Guid.CreateVersion7(),
                Order = order,
                AltText = $"{name} from the {view}",
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            });
        }

        foreach (var (text, status) in new[] { (ApprovedReview, ProductReviewStatus.Approved), (PendingReview, ProductReviewStatus.Pending) })
        {
            await dbContext.ProductReviews.AddAsync(new()
            {
                Product = product,
                Rating = 5,
                Text = text,
                Status = status,
                CreatedOn = DateTimeOffset.UtcNow,
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }, cancellationToken);
        }

        await dbContext.Products.AddAsync(product, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (product, category.Name!);
    }

    private static string ProductUrl(int shortId) => CultureInfoManager.InvariantGlobalization ? $"{PageUrls.Product}/{shortId}" : $"en-US{PageUrls.Product}/{shortId}";
}
