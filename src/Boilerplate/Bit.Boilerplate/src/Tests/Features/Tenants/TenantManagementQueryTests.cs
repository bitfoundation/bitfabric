using Microsoft.AspNetCore.OData;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public partial class TenantManagementQueryTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// GetTenants pages itself, taking ODataQueryOptions rather than [EnableQuery], and used to skip the $top limit
    /// [EnableQuery] keeps to (EnableQueryFeatures' maxTopValue), so a caller could read any number of rows in one request.
    /// The limit is lowered here, so a few rows of the test's own go over it.
    /// </summary>
    [TestMethod]
    public async Task GetTenants_Should_RefuseATopOverTheLimit_AndGiveEveryRowWithoutATop()
    {
        const int maxTop = 2;

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.PostConfigure<ODataOptions>(options => options.SetMaxTop(maxTop)))
            .Start(TestContext.CancellationToken);

        var prefix = $"q{Guid.NewGuid():N}"[..16];

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.Tenants.AddRangeAsync(new[] { "a", "b", "c" }.Select(letter => new Tenant { Name = $"{prefix}{letter}", Title = "Query limit test" }), TestContext.CancellationToken);

            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        await using var client = server.CreateAppClient();

        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(client, email, TestContext.CancellationToken);

        var tenantManagementController = client.GetController<ITenantManagementController>();
        var ofThisTest = $"startswith({nameof(TenantDto.Name)},'{prefix}')";

        var page = await tenantManagementController.WithQuery(new ODataQuery { Filter = ofThisTest, Top = maxTop }.ToString())
            .GetTenants(TestContext.CancellationToken);

        Assert.AreEqual(3, page.TotalCount);
        Assert.HasCount(maxTop, page.Items);

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => tenantManagementController.WithQuery(new ODataQuery { Filter = ofThisTest, Top = maxTop + 1 }.ToString())
            .GetTenants(TestContext.CancellationToken));

        // The data grid's CSV and Excel export sends no $top to read every matching row.
        var all = await tenantManagementController.WithQuery(new ODataQuery { Filter = ofThisTest }.ToString())
            .GetTenants(TestContext.CancellationToken);

        Assert.HasCount(3, all.Items);
    }
}
