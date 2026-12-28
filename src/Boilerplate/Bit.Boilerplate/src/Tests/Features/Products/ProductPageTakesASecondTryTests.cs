using Bunit;
using Bit.BlazorUI;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Client.Core.Components.Pages;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class ProductPageTakesASecondTryTests
{
    private readonly ProductDto product = new() { Id = Guid.NewGuid(), ShortId = 10_001, Name = "Tripod table lamp", Price = 79 };

    /// <summary>The connection drops while a product loads: the product is still for sale, so its page offers to try again.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task AProductThatFailsToLoad_Should_ComeWithTryAgain()
    {
        var products = Products();
        A.CallTo(() => products.Get(product.ShortId, A<CancellationToken>._)).Throws(new TransientException("Offline")).Once().Then.Returns(product);

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddScoped(_ => products));
        var page = Render<ProductPage>(ctx, parameters => parameters.Add(x => x.Id, product.ShortId));

        page.WaitForAssertion(() => Assert.Contains(AppStrings.LoadFailed, page.Markup));
        Assert.DoesNotContain(AppStrings.NotFoundText, page.Markup);

        await page.FindComponent<LoadFailedMessage>().Find("button").ClickAsync();

        page.WaitForAssertion(() => Assert.Contains(product.Name!, page.Markup));
        Assert.DoesNotContain(AppStrings.LoadFailed, page.Markup);
    }

    /// <summary>
    /// With the arrow keys a shopper passes each star on the way to the one they mean: only the first and the last are sent, one
    /// after the other. A star given after that changes the rating, and one that couldn't be sent leaves the stars as they were.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task TheStars_Should_TakeAnotherPress()
    {
        List<int> sent = [];
        TaskCompletionSource<ProductDto> firstOne = new();
        var products = Products();
        A.CallTo(() => products.Rate(product.ShortId, A<ProductRatingDto>._, A<CancellationToken>._)).ReturnsLazily((int _, ProductRatingDto rating, CancellationToken _) =>
        {
            sent.Add(rating.Stars);

            return rating.Stars switch
            {
                1 => firstOne.Task,
                2 => throw new TransientException("Offline"),
                _ => Task.FromResult(product)
            };
        });

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddScoped(_ => products));
        var reviews = Render<ProductReviews>(ctx, parameters => parameters.Add(x => x.Product, product));

        var stars = reviews.FindComponents<BitRating>().Single(rating => rating.Instance.ReadOnly is false);
        Task Press(int count) => reviews.InvokeAsync(() => stars.Instance.ValueChanged.InvokeAsync(count));

        var arrows = Press(1);
        foreach (var star in (int[])[2, 3, 4])
        {
            await Press(star);
        }
        Assert.AreSequenceEqual([1], sent);

        firstOne.SetResult(product);
        await arrows;
        Assert.AreSequenceEqual([1, 4], sent);

        await Press(5);
        Assert.AreSequenceEqual([1, 4, 5], sent);

        await Press(2);
        Assert.AreEqual(5, stars.Instance.Value, "The stars show a rating the server doesn't have.");
        Assert.IsFalse(stars.Instance.ReadOnly);
    }

    private static IRenderedComponent<T> Render<T>(BunitContext ctx, Action<ComponentParameterCollectionBuilder<T>> parameters) where T : IComponent
        => ctx.Render<CascadingAuthenticationState>(state => state.AddChildContent(parameters)).FindComponent<T>();

    private static IProductViewController Products()
    {
        var products = A.Fake<IProductViewController>();
        A.CallTo(() => products.GetSiblings(A<int>._, A<CancellationToken>._)).Returns(new List<ProductDto>());
        A.CallTo(() => products.GetSimilar(A<int>._, A<CancellationToken>._)).Returns(new List<ProductDto>());
        A.CallTo(() => products.GetReviews(A<int>._, A<CancellationToken>._)).Returns(new PagedResponse<ProductReviewDto>([], 0));
        return products;
    }
}
