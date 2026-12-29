using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public class AnInvitationGoesWhereItWasSentTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>Someone found by her email isn't texted too, whether the inviter typed no number or one that isn't hers.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AnInvitationByEmail_Should_NotBeTextedToo(bool typesAnotherNumber)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var inviteeClient = server.CreateAppClient();
        var (inviteeEmail, inviteeId) = await TestAccountUtils.CreateAndSignIn(inviteeClient, cancellationToken);
        var phoneNumber = $"+1{Random.Shared.Next(200, 1000)}{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 9000)}";
        var typedNumber = typesAnotherNumber ? $"+1{Random.Shared.Next(200, 1000)}{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 9000)}" : null;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.Id == inviteeId)
                .ExecuteUpdateAsync(user => user.SetProperty(u => u.PhoneNumber, phoneNumber), cancellationToken);
        }

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, _) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);
        var tenants = adminClient.GetController<ITenantController>();
        var tenant = await tenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        await tenants.InviteUser(new() { Email = inviteeEmail, PhoneNumber = typedNumber }, cancellationToken);

        await server.WaitForCapturedEmail(inviteeEmail, email => email.Kind is CapturedEmailKind.TenantInvitation, cancellationToken);
        Assert.IsEmpty(server.ApiApp.Services.GetRequiredService<SmsCaptureStore>().Captured.Where(sms => sms.PhoneNumber == phoneNumber || sms.PhoneNumber == typedNumber));
    }

    /// <summary>Saving a tenant that is already off ends the sessions still in it, as when the first save stopped before it got to them, and a cache that doesn't answer keeps none of them alive.</summary>
    [TestMethod]
    public async Task SavingAnInactiveTenant_Should_EndTheSessionsLeftInIt()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IOutputCacheStore, CacheThatDoesntAnswer>())).Start(cancellationToken);

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await TestAccountUtils.CreateAndSignIn(memberClient, cancellationToken);

        Tenant tenant = new() { Name = $"t{Guid.NewGuid():N}", Title = "Closed", IsActive = false };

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
        await Assert.ThrowsAsync<Exception>(() => tenants.Update(saved, cancellationToken));

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.AnyAsync(session => session.UserId == memberId, cancellationToken));
        }
    }

    private sealed class CacheThatDoesntAnswer : IOutputCacheStore
    {
        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken) => throw new TimeoutException();

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
