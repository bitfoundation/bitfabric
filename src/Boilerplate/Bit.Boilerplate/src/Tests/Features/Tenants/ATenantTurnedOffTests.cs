using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public class ATenantTurnedOffTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>Turning a tenant off signs out everyone who is in it.</summary>
    [TestMethod]
    public async Task ATenantTurnedOff_Should_EndTheSessionsInIt()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await TestAccountUtils.CreateAndSignIn(memberClient, cancellationToken);

        Tenant tenant = new() { Name = $"t{Guid.NewGuid():N}", Title = "Contoso", IsActive = true };

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Tenants.AddAsync(tenant, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await dbContext.UserSessions.Where(session => session.UserId == memberId).ExecuteUpdateAsync(session => session.SetProperty(s => s.TenantId, tenant.Id), cancellationToken);
        }

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        var tenants = adminClient.GetController<ITenantManagementController>();
        var saved = (await tenants.WithQuery(new ODataQuery { Filter = $"Id eq {tenant.Id}" }.ToString()).GetTenants(cancellationToken)).Items.Single();
        saved.IsActive = false;
        await tenants.Update(saved, cancellationToken);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.AnyAsync(session => session.UserId == memberId, cancellationToken));
        }
    }
}
