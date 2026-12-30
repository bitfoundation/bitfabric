using Bunit;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Client.Core.Components.Pages;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class TheProductPageFollowsTheShopperTests
{
    private readonly ProductDto lamp = new() { Id = Guid.NewGuid(), ShortId = 10_001, Name = "Tripod table lamp", CategoryName = "Lighting", Price = 79 };
    private readonly ProductDto backpack = new() { Id = Guid.NewGuid(), ShortId = 10_002, Name = "City backpack", CategoryName = "Bags", Price = 60 };

    /// <summary>A shopper goes on to another product while the first one still loads, and its answer comes last.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ALateAnswer_Should_NotTakeThePlaceOfTheProductOpenedSince()
    {
        TaskCompletionSource<ProductDto> slow = new();
        TaskCompletionSource<List<ProductDto>> slowSiblings = new();
        var products = Products();
        A.CallTo(() => products.Get(lamp.ShortId, A<CancellationToken>._)).Returns(slow.Task);
        A.CallTo(() => products.GetSiblings(lamp.ShortId, A<CancellationToken>._)).Returns(slowSiblings.Task);
        A.CallTo(() => products.Get(backpack.ShortId, A<CancellationToken>._)).Returns(backpack);

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddScoped(_ => products));
        var page = Open(ctx, lamp.ShortId);
        page.Render(parameters => parameters.Add(x => x.Id, backpack.ShortId));
        page.WaitForAssertion(() => Assert.Contains(backpack.Name!, page.Markup));

        await page.InvokeAsync(() =>
        {
            slow.SetResult(lamp);
            slowSiblings.SetResult([new() { Id = Guid.NewGuid(), ShortId = 10_003, Name = "Reading floor lamp", Price = 90 }]);
        });

        Assert.Contains(backpack.Name!, page.Markup);
        Assert.DoesNotContain(lamp.Name!, page.Markup, "The page shows the product the shopper left.");
        Assert.DoesNotContain("Reading floor lamp", page.Markup, "The page shows what goes with the product the shopper left.");
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ARowOfOtherProductsThatFails_Should_LeaveTheProductAlone()
    {
        var products = Products();
        A.CallTo(() => products.Get(lamp.ShortId, A<CancellationToken>._)).Returns(lamp);
        A.CallTo(() => products.GetSiblings(lamp.ShortId, A<CancellationToken>._)).Returns([new() { Id = Guid.NewGuid(), ShortId = 10_003, Name = "Reading floor lamp", Price = 90 }]);
        A.CallTo(() => products.GetSimilar(lamp.ShortId, A<CancellationToken>._)).ThrowsAsync(new TransientException("Offline"));

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddScoped(_ => products));
        var page = Open(ctx, lamp.ShortId);

        page.WaitForAssertion(() => Assert.Contains("Reading floor lamp", page.Markup));
        Assert.Contains(lamp.Name!, page.Markup);
        Assert.DoesNotContain(AppStrings.SimilarProducts, page.Markup);
    }

    private static IRenderedComponent<ProductPage> Open(BunitContext ctx, int id)
        => ctx.Render<CascadingAuthenticationState>(state => state.AddChildContent<ProductPage>(parameters => parameters.Add(x => x.Id, id))).FindComponent<ProductPage>();

    private static IProductViewController Products()
    {
        var products = A.Fake<IProductViewController>();
        A.CallTo(() => products.GetSiblings(A<int>._, A<CancellationToken>._)).Returns(new List<ProductDto>());
        A.CallTo(() => products.GetSimilar(A<int>._, A<CancellationToken>._)).Returns(new List<ProductDto>());
        A.CallTo(() => products.GetReviews(A<int>._, A<CancellationToken>._)).Returns(new PagedResponse<ProductReviewDto>([], 0));
        return products;
    }
}
