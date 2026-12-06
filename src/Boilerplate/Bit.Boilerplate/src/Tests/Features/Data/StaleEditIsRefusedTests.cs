//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Tenants;
//#if (module == "Admin")
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
//#endif

namespace Boilerplate.Tests.Features.Data;

/// <summary>
/// <c>DoNotParallelize</c>: a product is created through the real <c>ProductController.Create</c>, whose ShortId comes from
/// a coarse clock reading on a provider without its sequence, so two creates close together collide.
/// </summary>
[TestClass, DoNotParallelize]
public class StaleEditIsRefusedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Two people edit the same record: the second save, made on what both had read, is refused rather than silently
    /// overwriting the first, which survives; once reloaded, it goes through. Every record's version moves on each save,
    /// on SQLite, the default database, too, where nothing in the database moves it.
    /// </summary>
    [TestMethod]
    public async Task StaleEditIsRefused()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var tenantId = Guid.NewGuid();

        try
        {
            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await dbContext.Tenants.AddAsync(new Tenant { Id = tenantId, Name = $"concurrency-{Guid.NewGuid():N}", Title = "original" }, TestContext.CancellationToken);
                await dbContext.SaveChangesAsync(TestContext.CancellationToken);
            }

            // Two requests, each holding the version it read, as a client sends it back.
            await using var firstRequest = server.ApiApp.Services.CreateAsyncScope();
            await using var secondRequest = server.ApiApp.Services.CreateAsyncScope();
            var first = await firstRequest.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.SingleAsync(t => t.Id == tenantId, TestContext.CancellationToken);
            var second = await secondRequest.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.SingleAsync(t => t.Id == tenantId, TestContext.CancellationToken);

            first.Title = "written by the first";
            await firstRequest.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync(TestContext.CancellationToken);

            second.Title = "written by the second";
            await Assert.ThrowsExactlyAsync<ConflictException>(() => secondRequest.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync(TestContext.CancellationToken),
                "A save based on a version already superseded overwrites the first person's edit.");

            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.AsNoTracking().SingleAsync(t => t.Id == tenantId, TestContext.CancellationToken);
                Assert.AreEqual("written by the first", saved.Title, "The first person's edit is lost.");
            }
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.Where(t => t.Id == tenantId).ExecuteDeleteAsync(CancellationToken.None);
        }
        //#if (module == "Admin")

        // Two admins in the product editor, through the app's own clients.
        await using var firstAdmin = await SignInStoreAdmin(server);
        await using var secondAdmin = await SignInStoreAdmin(server);

        var firstProducts = firstAdmin.GetController<IProductController>();
        var secondProducts = secondAdmin.GetController<IProductController>();

        var categoryId = (await firstAdmin.GetController<ICategoryController>().Get(TestContext.CancellationToken)).First().Id;
        var product = await firstProducts.Create(new() { Id = Guid.CreateSequentialGuid(), Name = $"stale-edit-{Guid.NewGuid():N}", Price = 1_000M, CategoryId = categoryId }, TestContext.CancellationToken);

        try
        {
            var firstForm = await firstProducts.Get(product.Id, TestContext.CancellationToken);
            var secondForm = await secondProducts.Get(product.Id, TestContext.CancellationToken);

            firstForm.Price = 2_000M;
            await firstProducts.Update(firstForm, TestContext.CancellationToken);

            secondForm.Price = 3_000M;
            await Assert.ThrowsExactlyAsync<ConflictException>(() => secondProducts.Update(secondForm, TestContext.CancellationToken),
                "The second admin's stale save overwrites the first one's.");

            var reloaded = await secondProducts.Get(product.Id, TestContext.CancellationToken);
            Assert.AreEqual(2_000M, reloaded.Price, "The second admin doesn't see the first one's edit after reloading.");

            reloaded.Price = 3_000M;
            Assert.AreEqual(3_000M, (await secondProducts.Update(reloaded, TestContext.CancellationToken)).Price, "Once reloaded, the edit is still refused.");
        }
        finally
        {
            try
            {
                var latest = await firstProducts.Get(product.Id, CancellationToken.None);
                await firstProducts.Delete(latest.Id, latest.Version, CancellationToken.None);
            }
            catch (Exception) { }
        }
        //#endif
    }
    //#if (module == "Admin")

    /// <summary>The seeded store admin of the default store: a privileged session, a selected store and ProductCatalog_Manage.</summary>
    private async Task<AppClient> SignInStoreAdmin(AppTestServer server)
    {
        var client = server.CreateAppClient();

        Assert.IsFalse(await client.AuthManager.SignIn(new() { Email = "store-admin@bitfabric.co", Password = "12345678" }, TestContext.CancellationToken), "The store admin is asked for a second factor.");

        return client;
    }
    //#endif
}
