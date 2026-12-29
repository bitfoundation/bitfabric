using Microsoft.EntityFrameworkCore;

namespace Boilerplate.Tests.Features.Data;

/// <summary>An entity gets the filter on the current tenant only by <c>ITenantAware</c>, so one that forgets it stops the app at its first start.</summary>
[TestClass]
public class AnEntityOfATenantIsMarkedTests
{
    [TestMethod]
    public async Task AnEntityWithATenantIdOnly_Should_BeRefused()
    {
        await using var server = new AppTestServer();
        server.Build();

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();

        var refused = Assert.ThrowsExactly<InvalidOperationException>(() => new AppDbContextWithInvoices(options).Model);

        Assert.Contains(nameof(Invoice), refused.Message);
    }

    private class Invoice
    {
        public Guid Id { get; set; }

        public Guid TenantId { get; set; }
    }

    private class AppDbContextWithInvoices(DbContextOptions<AppDbContext> options) : AppDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Invoice>();
            base.OnModelCreating(modelBuilder);
        }
    }
}
