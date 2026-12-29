using Bunit;
using Bit.BlazorUI;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Client.Core.Components.Pages.Home;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class TheStoresListTakesAProductTwiceTests
{
    /// <summary>
    /// The products can move while a shopper scrolls: one added under "Newest first", or rated under "Best rated", pushes the
    /// others along, so the next page starts with a product that is on the screen already. The list shows it again and goes on.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task TheStoresList_Should_GoOn_WhenTheNextPageRepeatsAProduct()
    {
        List<ProductDto> firstPage = [.. Enumerable.Range(1, ProductsSection.PageSize).Select(Product)];
        List<ProductDto> nextPage = [firstPage[^1], Product(ProductsSection.PageSize + 1)];

        var products = A.Fake<IProductViewController>();
        A.CallTo(() => products.GetCategories(A<CancellationToken>._)).Returns(new List<CategoryDto>());
        A.CallTo(() => products.Get(A<CancellationToken>._)).ReturnsNextFromSequence(firstPage, nextPage);

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddScoped(_ => products));

        var section = ctx.Render<ProductsSection>();
        section.WaitForAssertion(() => Assert.HasCount(firstPage.Count, section.FindAll("article")));

        var list = section.FindComponent<BitInfiniteScrolling<ProductDto>>();
        await section.InvokeAsync(list.Instance.LoadMoreAsync);

        section.WaitForAssertion(() => Assert.HasCount(firstPage.Count + nextPage.Count, section.FindAll("article")));
        Assert.Contains(nextPage[^1].Name!, section.Markup);
    }

    private static ProductDto Product(int number) => new() { Id = Guid.NewGuid(), ShortId = 10_000 + number, Name = $"Product {number}", Price = number };
}
