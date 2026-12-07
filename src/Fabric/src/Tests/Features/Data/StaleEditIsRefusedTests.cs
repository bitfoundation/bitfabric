using Bit.Fabric.Server.Api.Features.Tenants;

namespace Bit.Fabric.Tests.Features.Data;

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
    }
}
