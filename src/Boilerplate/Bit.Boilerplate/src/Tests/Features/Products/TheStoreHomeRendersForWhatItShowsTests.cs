using Bunit;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Tests.Features.Diagnostics;
using Boilerplate.Client.Core.Components.Pages.Home;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class TheStoreHomeRendersForWhatItShowsTests
{
    /// <summary>
    /// MainLayout cascades the tenant's profile again on each of its renders, such as at a change of the theme or the
    /// connection. The store, every card of it included, renders again only for a change it shows.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task TheStoreHome_Should_RenderAgainOnlyForWhatItShows()
    {
        var products = A.Fake<IProductViewController>();
        A.CallTo(() => products.GetCategories(A<CancellationToken>._)).Returns(new List<CategoryDto>());

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddScoped(_ => products));
        TenantProfileDto profile = new() { AssistantName = "Ava", FeatureSwitches = { AiChat = FeatureAccess.Everyone } };

        var page = ctx.Render<CascadingAuthenticationState>(state => state
            .AddChildContent<CascadingValue<TenantProfileDto>>(cascade => cascade
                .Add(x => x.Value, profile)
                .AddChildContent<StoreHome>()));
        var store = page.FindComponent<StoreHome>();
        var layout = page.FindComponent<CascadingValue<TenantProfileDto>>();
        store.WaitForAssertion(() => Assert.Contains("Ava", store.Markup));
        var section = store.FindComponent<ProductsSection>();
        var renders = section.RenderCount;

        Cascade(profile);
        Assert.AreEqual(renders, section.RenderCount, "The store renders its products again though nothing on it changed.");

        Cascade(new() { AssistantName = "Sara", FeatureSwitches = { AiChat = FeatureAccess.Everyone } });
        store.WaitForAssertion(() => Assert.Contains("Sara", store.Markup));

        Cascade(new() { AssistantName = "Sara", FeatureSwitches = { AiChat = FeatureAccess.Off } });
        store.WaitForAssertion(() => Assert.DoesNotContain(AppStrings.StorePromiseSupport, store.Markup, "The store still offers a chat the tenant turned off."));

        void Cascade(TenantProfileDto value) => layout.Render(parameters => parameters.Add(x => x.Value, value).AddChildContent<StoreHome>());
    }
}
