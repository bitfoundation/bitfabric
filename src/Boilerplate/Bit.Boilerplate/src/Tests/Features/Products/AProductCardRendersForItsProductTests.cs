using Bunit;
using Bit.BlazorUI;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class AProductCardRendersForItsProductTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task AProductCard_Should_RenderAgainOnlyForAnotherProduct()
    {
        ProductDto product = new() { Id = Guid.NewGuid(), Name = "Tripod table lamp", Price = 79 };

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });
        var list = ctx.Render<CascadingAuthenticationState>(state => state.AddChildContent<ProductCard>(card => card.Add(x => x.Product, product)));
        var content = list.FindComponent<BitCard>();
        var renders = content.RenderCount;

        Render(product);
        Assert.AreEqual(renders, content.RenderCount, "The card renders again though its product is the same.");

        Render(new() { Id = product.Id, Name = "Tripod floor lamp", Price = 99 });
        Assert.Contains("Tripod floor lamp", list.Markup);

        void Render(ProductDto value) => list.Render(state => state.AddChildContent<ProductCard>(card => card.Add(x => x.Product, value)));
    }
}
