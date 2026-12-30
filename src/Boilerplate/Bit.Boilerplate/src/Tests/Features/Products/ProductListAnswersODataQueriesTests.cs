//+:cnd:noEmit
using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Shared.Features.Products;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class ProductListAnswersODataQueriesTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The shop's product list answers OData's filters - on a mapped property too, such as the category's name - sorting,
    /// paging and <c>$select</c> row for row as the database answers the same query, on the project's own database, where
    /// <c>contains</c> and ordering translate their own way; and a malformed query is the caller's 400, never a 500 or a
    /// filter silently ignored. The values queried for come from the catalogue itself, so it holds for any catalogue.
    /// </summary>
    // DoNotParallelize: other tests add products to this store meanwhile, in the same database.
    [TestMethod, DoNotParallelize]
    public async Task ProductListAnswersODataQueries()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var catalogue = await StoreProducts(dbContext).Select(p => new { p.Price, p.Name, CategoryName = p.Category!.Name }).ToArrayAsync(TestContext.CancellationToken);
        Assert.IsGreaterThan(2, catalogue.Length, "The shop has too few products for the queries to mean anything.");

        var prices = catalogue.Select(p => p.Price).Order().ToArray();
        var median = (long)Math.Floor(prices[prices.Length / 2]);
        var low = (long)Math.Floor(prices[prices.Length / 4]);
        var high = (long)Math.Ceiling(prices[prices.Length * 3 / 4]);
        var category = catalogue[0].CategoryName!;
        var word = catalogue.SelectMany(p => (p.Name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)).First(part => part.Length >= 3);

        // Sorted by ShortId last wherever the requested order has ties, so the two lists differ only by what OData did.
        foreach (var (odata, expected) in new (string, Func<IQueryable<Product>, IQueryable<Product>>)[]
        {
            ($"$filter=Price gt {median}&$orderby=Price desc,ShortId", q => q.Where(p => p.Price > median).OrderByDescending(p => p.Price).ThenBy(p => p.ShortId)),
            ($"$filter=CategoryName eq '{Literal(category)}'&$orderby=Name,ShortId", q => q.Where(p => p.Category!.Name == category).OrderBy(p => p.Name).ThenBy(p => p.ShortId)),
            ($"$filter=contains(Name,'{Literal(word)}')&$orderby=ShortId", q => q.Where(p => p.Name!.Contains(word)).OrderBy(p => p.ShortId)),
            ($"$filter=Price ge {low} and Price le {high}&$orderby=Price,ShortId", q => q.Where(p => p.Price >= low && p.Price <= high).OrderBy(p => p.Price).ThenBy(p => p.ShortId)),
            ("$orderby=Name,ShortId&$skip=1&$top=2", q => q.OrderBy(p => p.Name).ThenBy(p => p.ShortId).Skip(1).Take(2)),
            ($"$filter=Price ge {low}&$orderby=Price desc,ShortId&$skip=1&$top=2", q => q.Where(p => p.Price >= low).OrderByDescending(p => p.Price).ThenBy(p => p.ShortId).Skip(1).Take(2)),
            ("$orderby=RatingsCount gt 0 desc,AverageRating desc,ShortId", q => q.OrderByDescending(p => p.Ratings.Any()).ThenByDescending(p => p.Ratings.Average(r => (double?)r.Stars)).ThenBy(p => p.ShortId)),
        })
        {
            var answered = (await Query(server, odata)).Select(item => ValueOf(item, "shortId")!.GetValue<int>()).ToArray();
            var fromDatabase = await expected(StoreProducts(dbContext)).Select(p => p.ShortId).ToArrayAsync(TestContext.CancellationToken);

            Assert.IsNotEmpty(fromDatabase, $"'{odata}' matches no product, so the comparison would pass on two empty lists.");
            Assert.AreSequenceEqual(fromDatabase, answered, $"'{odata}' answers [{string.Join(", ", answered)}], the database [{string.Join(", ", fromDatabase)}].");
        }

        var selected = await Query(server, "$select=ShortId,Name&$orderby=ShortId&$top=3");
        var expectedSelection = await StoreProducts(dbContext).OrderBy(p => p.ShortId).Take(3).Select(p => new { p.ShortId, p.Name }).ToArrayAsync(TestContext.CancellationToken);

        Assert.HasCount(expectedSelection.Length, selected);

        foreach (var (item, expected) in selected.Zip(expectedSelection))
        {
            Assert.AreSequenceEqual(new[] { "name", "shortid" }, item!.AsObject().Select(pair => pair.Key.ToLowerInvariant()).Order().ToArray(), $"$select=ShortId,Name answers {item.ToJsonString()}.");
            Assert.AreEqual(expected.ShortId, ValueOf(item, "shortId")!.GetValue<int>());
            Assert.AreEqual(expected.Name, ValueOf(item, "name")!.GetValue<string>());
        }

        using var httpClient = server.CreateRawHttpClient();
        using var malformed = await httpClient.GetAsync($"api/v1/ProductView/Get?$filter=NoSuchProperty eq 1&v={Guid.NewGuid():N}", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, malformed.StatusCode, "A filter on a property that doesn't exist isn't refused as the caller's mistake.");
    }

    /// <summary>What the shop's search box asks finds a product by its name or its category's, however they are typed.</summary>
    [TestMethod]
    public async Task AProduct_Should_BeFound_HoweverItIsTyped()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var shortId = Random.Shared.Next(1_000_000, int.MaxValue);
        var uniqueWord = $"{Guid.NewGuid():N}";

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.Products.AddAsync(new()
            {
                ShortId = shortId,
                Name = $"Café صندلي {uniqueWord}",
                Price = 1,
                Category = new()
                {
                    Name = $"Déco كتاب {uniqueWord}",
                    //#if (multitenant == true)
                    TenantId = TenantConfiguration.FallbackTenantId
                    //#endif
                },
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        foreach (var (field, typed) in new[] { (nameof(ProductDto.SearchText), "CAFE صندلی"), (nameof(ProductDto.CategorySearchText), "deco کتاب") })
        {
            var answered = await Query(server, $"$filter=contains({field},'{Literal($"{typed} {uniqueWord}".ToSearchText())}')");
            Assert.AreEqual(shortId, ValueOf(Assert.ContainsSingle(answered), "shortId")!.GetValue<int>());
            Assert.IsNull(ValueOf(answered[0], field), "The answer carries what only the filter needs.");
        }
    }

    /// <summary>A query key of its own, so the answer is OData's rather than one a cache kept for the same url.</summary>
    private async Task<JsonArray> Query(AppTestServer server, string odata)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var response = await httpClient.GetAsync($"api/v1/ProductView/Get?{odata}&v={Guid.NewGuid():N}", TestContext.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"'{odata}' answered {(int)response.StatusCode}: {body}");

        return JsonNode.Parse(body)!.AsArray();
    }

    /// <summary>Case-insensitive: a plain answer is camelCase, a $select'ed one has the CLR names.</summary>
    private static JsonNode? ValueOf(JsonNode? item, string name) =>
        item!.AsObject().FirstOrDefault(pair => string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)).Value;

    private static string Literal(string value) => Uri.EscapeDataString(value.Replace("'", "''"));

    /// <summary>What an anonymous visitor's list shows, published only: the host's store where there are stores.</summary>
    private static IQueryable<Product> StoreProducts(AppDbContext dbContext)
    {
        //#if (multitenant == true)
        return dbContext.Products.IgnoreQueryFilters().Where(p => p.IsPublished && p.TenantId == TenantConfiguration.FallbackTenantId);
        //#else
        return dbContext.Products.IgnoreQueryFilters().Where(p => p.IsPublished);
        //#endif
    }
}
