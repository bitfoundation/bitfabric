//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Tests.Features.Products;

/// <summary>
/// <c>DoNotParallelize</c>: products are created through the real <c>ProductController.Create</c>, whose ShortId follows
/// the highest one on a provider without its sequence, so two creates at the same moment collide.
/// </summary>
[TestClass, DoNotParallelize]
public class ProductShortIdTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// An admin entering a catalog adds one product right after another: each is added, with a ShortId, the number in its
    /// address, of its own.
    /// </summary>
    [TestMethod]
    public async Task ProductsAddedBackToBackGetShortIdsOfTheirOwn()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        string email = TestData.DefaultTestEmail, password = TestData.DefaultTestPassword;
        //#if (multitenant == true)
        // The seeded store admin of the default store: a privileged session, a selected store and ProductCatalog_Manage.
        (email, password) = ("store-admin@bitfabric.co", "12345678");
        //#endif
        Assert.IsFalse(await client.AuthManager.SignIn(new() { Email = email, Password = password }, TestContext.CancellationToken), "The admin is asked for a second factor.");

        var products = client.GetController<IProductController>();
        var categoryId = (await client.GetController<ICategoryController>().Get(TestContext.CancellationToken)).First().Id;

        List<ProductDto> added = [];
        try
        {
            for (var i = 0; i < 2; i++)
            {
                added.Add(await products.Create(new() { Id = Guid.CreateSequentialGuid(), Name = $"short-id-{Guid.NewGuid():N}", Price = 1_000M, CategoryId = categoryId }, TestContext.CancellationToken));
            }

            Assert.AreNotEqual(added[0].ShortId, added[1].ShortId, "Two products share the number in their address.");
        }
        finally
        {
            foreach (var product in added)
            {
                await products.Delete(product.Id, product.Version, CancellationToken.None);
            }
        }
    }
}
