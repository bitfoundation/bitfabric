//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Server.Api.Features.Categories;
using Boilerplate.Shared.Features.Products;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class TheStoresListsTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The products beside another one are its neighbors by number, so a shopper who goes from one to the next sees the whole
    /// category rather than the same few.
    /// </summary>
    [TestMethod]
    public async Task TheStoresLists_Should_ShowPublishedProductsOnly_AndNeighborsFirst()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var name = $"Lists {Guid.NewGuid():N}"[..20];
        var first = Random.Shared.Next(1_000_000, int.MaxValue - 100);
        Category category = new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        };

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            for (var number = 0; number < 6; number++)
            {
                await dbContext.Products.AddAsync(new()
                {
                    Id = Guid.NewGuid(),
                    ShortId = first + number,
                    Name = $"{name} {number}",
                    Price = 20,
                    IsPublished = number is not 3,
                    Category = category,
                    //#if (multitenant == true)
                    TenantId = TenantConfiguration.FallbackTenantId
                    //#endif
                }, cancellationToken);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await using var visitor = server.CreateAppClient();
        var store = visitor.GetController<IProductViewController>();

        var siblings = await store.WithQuery(new ODataQuery { Top = 2 }).GetSiblings(first + 4, cancellationToken);
        Assert.AreSequenceEqual([first + 5, first + 2], siblings.Select(product => product.ShortId));

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => store.Get(first + 3, cancellationToken));
        Assert.DoesNotContain(product => product.CategoryName == name, await store.GetSiblings(first + 3, cancellationToken), "A product that isn't published tells what its category is.");
    }

    // DoNotParallelize: other tests compare the whole store with what the api answers, which more than a page of products breaks.
    [TestMethod, DoNotParallelize]
    public async Task TheStoresLists_Should_GiveAPageOfProducts_WithTheirPicturesInOrder()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var name = $"Pages {Guid.NewGuid():N}"[..20];
        var first = Random.Shared.Next(1_000_000, int.MaxValue - 200);
        Category category = new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        };

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.Products.AddRangeAsync(Enumerable.Range(0, 102).Select(number => new Product
            {
                Id = Guid.NewGuid(),
                ShortId = first + number,
                Name = $"{name} {number}",
                Price = 20,
                IsPublished = true,
                Category = category,
                // The ids run against the order.
                Images = number is not 1 ? [] : [.. Enumerable.Range(0, 3).Select(order => new ProductImage
                {
                    Id = new Guid($"{9 - order}{Guid.NewGuid().ToString()[1..]}"),
                    Order = order,
                    AltText = $"Picture {order}",
                    //#if (multitenant == true)
                    TenantId = TenantConfiguration.FallbackTenantId
                    //#endif
                })],
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }), cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await using var visitor = server.CreateAppClient();
        var store = visitor.GetController<IProductViewController>();

        try
        {
            Assert.HasCount(100, await store.GetSiblings(first, cancellationToken));

            var product = (await store.WithQuery(new ODataQuery { Top = 1, Expand = nameof(ProductDto.Images) }).GetSiblings(first, cancellationToken)).Single();
            Assert.AreSequenceEqual(["Picture 0", "Picture 1", "Picture 2"], product.Images.Select(image => image.AltText));
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Products.IgnoreQueryFilters().Where(product => product.CategoryId == category.Id).ExecuteDeleteAsync(CancellationToken.None);
        }
    }
    //#if (database == "PostgreSQL" || database == "SqlServer")

    /// <summary>The assistant searches with a sentence, which no product's name holds as a whole.</summary>
    [TestMethod]
    public async Task ASearchByASentenceInDevelopment_Should_FindTheProductsThatHoldItsWords()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var word = $"w{Guid.NewGuid():N}"[..12];
        var first = Random.Shared.Next(1_000_000, int.MaxValue - 100);
        Category category = new()
        {
            Id = Guid.NewGuid(),
            Name = $"Lámpás {word}",
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        };

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        foreach (var (name, number) in new[] { "Floor", "Réading", "Desk" }.Select((name, number) => (name, number)))
        {
            await dbContext.Products.AddAsync(new()
            {
                Id = Guid.NewGuid(),
                ShortId = first + number,
                Name = $"{name} {word} {number}",
                Price = 20,
                IsPublished = true,
                Category = category,
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var products = scope.ServiceProvider.GetRequiredService<ProductEmbeddingService>();

        var found = await (await products.SearchProducts($"Something warm for reading at night, {word}!", cancellationToken)).IgnoreQueryFilters().Take(3).Select(product => product.ShortId).ToArrayAsync(cancellationToken);
        Assert.AreSequenceEqual([first + 1, first, first + 2], found);

        Assert.IsEmpty(await (await products.SearchProducts("?!", cancellationToken)).IgnoreQueryFilters().ToArrayAsync(cancellationToken));
    }
    //#endif
}
