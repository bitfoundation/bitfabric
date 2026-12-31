//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>What the tests of user groups, features and quotas set up over and over.</summary>
public static class UserGroupTestUtils
{
    public static ClaimDto Feature(string feature) => new() { ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature };

    public static ClaimDto Quota(AppQuota quota, string value) => new() { ClaimType = quota.ClaimType, ClaimValue = value };

    /// <summary>A global admin with a verified session. Dispose the grant, as with <see cref="TestAccountUtils.MakeGlobalAdmin"/>.</summary>
    public static async Task<(Guid UserId, TestAccountUtils.GlobalAdminGrant Grant)> SignInGlobalAdmin(AppClient client, CancellationToken cancellationToken)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        return (userId, grant);
    }

    /// <summary>A member of the seeded tenant, where there are tenants, with these features of their own and a verified session.</summary>
    public static async Task<(string Email, Guid UserId)> SignInWithFeatures(AppClient client, CancellationToken cancellationToken, params string[] features)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        await using (var scope = client.Server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.UserClaims.AddRangeAsync(features.Select(feature => new UserClaim
            {
                UserId = userId,
                ClaimType = AppClaimTypes.FEATURES,
                ClaimValue = feature,
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }), cancellationToken);
            //#if (multitenant == true)
            await dbContext.TenantMemberships.AddAsync(new() { TenantId = TenantConfiguration.FallbackTenantId, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
            //#endif

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        //#if (multitenant == true)
        Assert.IsTrue(await client.AuthManager.SwitchTenant(TenantConfiguration.FallbackTenantId, cancellationToken));
        //#endif
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        return (email, userId);
    }

    /// <summary>A user group of the test's own, with these features and quotas. Whoever creates it needs each of them.</summary>
    public static async Task<Guid> CreateGroup(IRoleManagementController roles, CancellationToken cancellationToken, params ClaimDto[] claims)
    {
        var group = await roles.Create(new() { Name = $"ops-{Guid.NewGuid():N}" }, cancellationToken);

        if (claims.Length > 0)
        {
            await roles.AddClaims(group.Id, [.. claims], cancellationToken);
        }

        return group.Id;
    }

    public static async Task<string?[]> ReadClaims(AppTestServer server, Guid groupId, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RoleClaims.IgnoreQueryFilters()
            .Where(rc => rc.RoleId == groupId).Select(rc => rc.ClaimValue).ToArrayAsync(cancellationToken);
    }

    public static async Task<bool> IsInGroup(AppTestServer server, Guid userId, Guid groupId, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserRoles.IgnoreQueryFilters().AnyAsync(ur => ur.UserId == userId && ur.RoleId == groupId, cancellationToken);
    }
}
