//+:cnd:noEmit
using Boilerplate.Shared.Features.Tenants;
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Shared.Features.Products;
//#endif

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// A new database has two tenants, each with an admin, a member and data of its own, so signing in as each of the four
/// shows what a tenant keeps to itself.
/// </summary>
[TestClass]
public class TheSampleTenantsKeepToThemselvesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("willow", "Willow Home", "Stoneware cup set", "Ridge 45 pack")]
    [DataRow("summit", "Summit Outdoor", "Ridge 45 pack", "Stoneware cup set")]
    public async Task EachSampleTenantsPeopleSeeOnlyTheirOwn(string tenant, string title, string ownProduct, string othersProduct)
    {
        var cancellationToken = TestContext.CancellationToken;
        var others = tenant is "willow" ? "summit" : "willow";

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var admin = await SignIn(server, $"{tenant}-admin@bitfabric.co");
        await using var member = await SignIn(server, $"{tenant}-user@bitfabric.co");

        foreach (var client in new[] { admin, member })
        {
            var signedInto = await client.GetController<ITenantController>().GetCurrentTenant(cancellationToken);
            Assert.IsNotNull(signedInto);
            Assert.AreEqual(title, signedInto.Title);
        }

        // ---- The admin runs their own tenant, the member runs none ----
        var sampleUsers = new ODataQuery { Filter = "endswith(Email,'-user@bitfabric.co') or endswith(Email,'-admin@bitfabric.co')" };
        var users = (await admin.GetController<IUserManagementController>().WithQuery(sampleUsers).GetUsers(cancellationToken)).Items.Select(user => user.Email).ToArray();

        Assert.Contains($"{tenant}-admin@bitfabric.co", users);
        Assert.Contains($"{tenant}-user@bitfabric.co", users);
        Assert.DoesNotContain(email => email!.StartsWith(others, StringComparison.Ordinal), users, "An admin sees another tenant's people.");

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => member.GetController<IUserManagementController>().GetUsers(cancellationToken), "A member manages the tenant's people.");
        //#if (module == "Admin")

        var managed = await admin.GetController<IProductController>().Get(cancellationToken);
        Assert.Contains(product => product.Name == ownProduct, managed);
        Assert.DoesNotContain(product => product.Name == othersProduct, managed, "An admin manages another tenant's products.");
        //#endif
        //#if (module == "Sales")

        foreach (var client in new[] { admin, member })
        {
            var store = client.GetController<IProductViewController>();
            var shown = await store.Get(cancellationToken);
            Assert.Contains(product => product.Name == ownProduct, shown);
            Assert.DoesNotContain(product => product.Name == othersProduct, shown, "A tenant's people are shown another tenant's products.");

            var product = shown.First(product => product.Name == ownProduct);
            Assert.IsGreaterThan(0, product.RatingsCount, "The sample products have no ratings to show.");
            Assert.IsNotEmpty((await store.GetReviews(product.ShortId, cancellationToken)).Items, "The sample products have no reviews to show.");
        }
        //#endif
    }

    private async Task<AppClient> SignIn(AppTestServer server, string email)
    {
        var client = server.CreateAppClient();
        Assert.IsFalse(await client.AuthManager.SignIn(new() { Email = email, Password = "12345678" }, TestContext.CancellationToken), "A sample account is asked for a second factor.");

        return client;
    }
}
