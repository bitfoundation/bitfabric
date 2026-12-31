using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>A tenant always keeps an admin who can act, and someone who leaves it takes none of their rights there along.</summary>
[TestClass]
public class ATenantKeepsAnAdminTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AnAdminWhoLeftComesBackAsAMember()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, _) = await TenantTestUtils.CreateTenant(ownerClient, TestContext.CancellationToken);
        await using var adminClient = server.CreateAppClient();
        var adminId = await TenantTestUtils.Join(adminClient, ownerClient, tenantId, TestContext.CancellationToken, AppRoles.TenantAdmin);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.UserClaims.AddAsync(new() { UserId = adminId, TenantId = tenantId, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Management.Users_Manage }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        var users = adminClient.GetController<IUserManagementController>();
        await users.GetUsers(TestContext.CancellationToken);

        await adminClient.GetController<IUserController>().LeaveTenant(tenantId, TestContext.CancellationToken);
        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenantId, TestContext.CancellationToken));

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => users.GetUsers(TestContext.CancellationToken), "An admin who left came back as an admin.");

        await using var readScope = server.ApiApp.Services.CreateAsyncScope();
        var database = readScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.AreSequenceEqual(new[] { AppRoles.Members }, await database.UserRoles.Where(ur => ur.UserId == adminId && ur.TenantId == tenantId).Select(ur => ur.Role!.Name).ToArrayAsync(TestContext.CancellationToken));
        Assert.IsFalse(await database.UserClaims.AnyAsync(uc => uc.UserId == adminId && uc.TenantId == tenantId, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task TheLastAdminStaysUntilAnotherIsAppointed()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, ownerId) = await TenantTestUtils.CreateTenant(ownerClient, TestContext.CancellationToken);
        var adminRoleId = await TenantTestUtils.RoleId(server, tenantId, AppRoles.TenantAdmin, TestContext.CancellationToken);


        var ownersRoles = ownerClient.GetController<IRoleManagementController>();

        async Task AssertTheOwnerStays()
        {
            Func<Task>[] ways =
            [
                () => ownerClient.GetController<IUserController>().LeaveTenant(tenantId, TestContext.CancellationToken),
                () => ownersRoles.SetUserRole(new() { UserId = ownerId, RoleId = adminRoleId, IsInRole = false }, TestContext.CancellationToken),
                () => ownersRoles.RemoveAllUsersFromRole(adminRoleId, TestContext.CancellationToken)
            ];

            foreach (var way in ways)
            {
                Assert.AreEqual(AppStrings.TenantNeedsAnAdminErrorMessage, (await Assert.ThrowsExactlyAsync<BadRequestException>(way)).Message);
            }
        }

        await AssertTheOwnerStays();

        // An admin who is disabled can't take over, nor can one who hasn't accepted the invitation.
        await using var secondClient = server.CreateAppClient();
        var secondId = await TenantTestUtils.Join(secondClient, ownerClient, tenantId, TestContext.CancellationToken, AppRoles.TenantAdmin);
        await ownerClient.GetController<IUserManagementController>().Disable(secondId, TestContext.CancellationToken);
        await AssertTheOwnerStays();
        await ownerClient.GetController<IUserManagementController>().Enable(secondId, TestContext.CancellationToken);
        await SetAcceptedOn(server, tenantId, secondId, null);
        await AssertTheOwnerStays();
        await SetAcceptedOn(server, tenantId, secondId, DateTimeOffset.UtcNow);

        await ownerClient.GetController<IUserController>().LeaveTenant(tenantId, TestContext.CancellationToken);

        // The second admin is the last one now, and a global admin still takes them out.
        await using var globalAdminClient = server.CreateAppClient();
        var (globalAdminEmail, globalAdminId) = await TestAccountUtils.CreateAndSignIn(globalAdminClient, TestContext.CancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(globalAdminClient, globalAdminId, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(globalAdminClient, globalAdminEmail, TestContext.CancellationToken);
        await globalAdminClient.GetController<IRoleManagementController>().SetUserRole(new() { UserId = secondId, RoleId = adminRoleId, IsInRole = false }, TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserRoles.AnyAsync(ur => ur.RoleId == adminRoleId, TestContext.CancellationToken));
    }

    private async Task SetAcceptedOn(AppTestServer server, Guid tenantId, Guid userId, DateTimeOffset? acceptedOn)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantMemberships.Where(tm => tm.TenantId == tenantId && tm.UserId == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(tm => tm.AcceptedOn, acceptedOn), TestContext.CancellationToken);
    }
}
