using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Data;

/// <summary>An entity's own query filter works beside the tenant's, and one that would replace it stops the app at its first start.</summary>
[TestClass]
public class AnEntityOfATenantKeepsItsOwnFilterTests
{
    [TestMethod]
    public async Task ANamedFilter_Should_StandBesideTheTenants()
    {
        await using var server = new AppTestServer();
        server.Build();

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();

        var filters = new AppDbContextWithNamedFilter(options).Model.FindEntityType(typeof(Invoice))!.GetDeclaredQueryFilters();

        Assert.AreSequenceEqual(new[] { "Removed", "Tenant" }, filters.Select(filter => filter.Key!), SequenceOrder.InAnyOrder);
    }

    [TestMethod]
    public async Task AFilterWithoutAName_Should_BeRefused()
    {
        await using var server = new AppTestServer();
        server.Build();

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();

        var refused = Assert.ThrowsExactly<TargetInvocationException>(() => new AppDbContextWithUnnamedFilter(options).Model);

        Assert.Contains("named query filters", refused.InnerException!.Message);
    }

    private class Invoice : ITenantAware
    {
        public Guid Id { get; set; }

        public bool IsRemoved { get; set; }

        public Guid TenantId { get; set; }

        public Tenant? Tenant { get; set; }
    }

    private class AppDbContextWithNamedFilter(DbContextOptions<AppDbContext> options) : AppDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Invoice>().HasQueryFilter("Removed", invoice => invoice.IsRemoved == false);
            base.OnModelCreating(modelBuilder);
        }
    }

    private class AppDbContextWithUnnamedFilter(DbContextOptions<AppDbContext> options) : AppDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Invoice>().HasQueryFilter(invoice => invoice.IsRemoved == false);
            base.OnModelCreating(modelBuilder);
        }
    }
}
