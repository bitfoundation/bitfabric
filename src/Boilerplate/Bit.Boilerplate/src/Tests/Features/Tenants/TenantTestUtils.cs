using Boilerplate.Shared.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>What the tests of a tenant's users set up over and over.</summary>
public static class TenantTestUtils
{
    /// <summary>A new user who creates a tenant, which makes them its admin, and is in it with a verified session.</summary>
    public static async Task<(Guid TenantId, Guid OwnerId)> CreateTenant(AppClient client, CancellationToken cancellationToken)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        var tenant = await client.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await client.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        return (tenant.Id, userId);
    }

    /// <summary>A new user who was invited, is given a user group and maybe a feature, and is in the tenant with a verified session.</summary>
    public static async Task<Guid> Join(AppClient client, AppClient ownerClient, Guid tenantId, CancellationToken cancellationToken, string role = AppRoles.Members, string? feature = null)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await ownerClient.GetController<ITenantController>().InviteUser(new() { Email = email }, cancellationToken);

        await using (var scope = client.Server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            if (role is not AppRoles.Members)
                await dbContext.UserRoles.AddAsync(new() { UserId = userId, RoleId = await RoleId(client.Server, tenantId, role, cancellationToken), TenantId = tenantId }, cancellationToken);

            if (feature is not null)
                await dbContext.UserClaims.AddAsync(new() { UserId = userId, TenantId = tenantId, ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature }, cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        Assert.IsTrue(await client.AuthManager.SwitchTenant(tenantId, cancellationToken));
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        return userId;
    }

    public static async Task<Guid> RoleId(AppTestServer server, Guid tenantId, string name, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Roles.Where(role => role.TenantId == tenantId && role.Name == name).Select(role => role.Id).SingleAsync(cancellationToken);
    }
}
