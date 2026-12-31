//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.Identity;

/// <summary>
/// A user's own features and quotas, on top of what their user groups give them. Giving them is what a user group
/// manager does, so these need <see cref="AppFeatures.Management.Roles_Manage"/> too, and follow the same <see cref="ClaimGrantRules"/>.
//#if (multitenant == true)
/// They are stored for the tenant the admin is signed into, so they apply only while the user is signed into it, except
/// a quota that holds in every tenant (<see cref="ClaimGrantRules.HoldsInEveryTenant"/>).
//#endif
/// </summary>
public partial class UserManagementController
{
    [AutoInject] private ClaimGrantRules claimGrantRules = default!;

    [HttpGet("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task<UserClaimsDto> GetClaims(Guid userId, CancellationToken cancellationToken)
    {
        //#if (multitenant == true)
        await EnsureUserIsInCurrentTenant(userId, cancellationToken);
        var tenantId = User.GetTenantId();
        //#endif

        var grantableClaimTypes = ClaimGrantRules.GrantableClaimTypes;

        var claims = await UserClaimsOf(userId)
            .Where(uc => grantableClaimTypes.Contains(uc.ClaimType))
            .Select(uc => new ClaimDto { ClaimType = uc.ClaimType, ClaimValue = uc.ClaimValue })
            .ToListAsync(cancellationToken);

        var roles = await DbContext.Roles
            .Where(role => role.Users.Any(ur => ur.UserId == userId))
            //#if (multitenant == true)
            .Where(role => role.TenantId == null || role.TenantId == tenantId)
            //#endif
            .OrderBy(role => role.Name)
            .Select(role => new
            {
                role.Id,
                role.Name,
                Claims = role.Claims.Select(rc => new ClaimDto { ClaimType = rc.ClaimType, ClaimValue = rc.ClaimValue }).ToList()
            })
            .ToListAsync(cancellationToken);

        return new()
        {
            Groups = [.. roles.Select(role => new RoleDto { Id = role.Id, Name = role.Name })],
            Claims = claims,
            GroupClaims = [.. roles.SelectMany(role => claimGrantRules.ImpliedBy(role.Name, role.Claims)
                                                      .Select(c => new UserGroupClaimDto { RoleName = role.Name, ClaimType = c.ClaimType, ClaimValue = c.ClaimValue }))],
            //#if (multitenant == true)
            IsInTenant = await IsMember(userId, cancellationToken)
            //#endif
        };
    }

    [HttpPost("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task AddClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        await EnsureClaimsHoldFor(userId, claims, cancellationToken);

        await claimGrantRules.EnsureCallerCanGrant(User, claims, cancellationToken);

        var stored = await UserClaimsOf(userId).Select(uc => new ClaimDto { ClaimType = uc.ClaimType, ClaimValue = uc.ClaimValue }).ToListAsync(cancellationToken);

        await DbContext.UserClaims.AddRangeAsync(ClaimGrantRules.ExceptStored(claims, stored).Select(claim => NewUserClaim(userId, claim)), cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    [HttpPost("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task UpdateClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        await EnsureClaimsHoldFor(userId, claims, cancellationToken);

        await claimGrantRules.EnsureCallerCanGrant(User, claims, cancellationToken);

        ClaimGrantRules.EnsureSingleValuedClaimsAreNotRepeated(claims);

        foreach (var claim in claims)
        {
            var existing = await StoredClaims(userId, claim).ToListAsync(cancellationToken);

            if (existing is [var same] && same.ClaimValue == claim.ClaimValue)
                continue;

            DbContext.UserClaims.RemoveRange(existing);
            await DbContext.UserClaims.AddAsync(NewUserClaim(userId, claim), cancellationToken);
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    [HttpPost("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task DeleteClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        await EnsureUserExists(userId, cancellationToken);

        claimGrantRules.EnsureCallerCanRevoke(User, claims);

        foreach (var claim in claims)
        {
            DbContext.UserClaims.RemoveRange(await StoredClaims(userId, claim).ToListAsync(cancellationToken));
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureUserExists(Guid userId, CancellationToken cancellationToken)
    {
        //#if (multitenant == true)
        await EnsureUserIsInCurrentTenant(userId, cancellationToken);
        //#endif

        if (await DbContext.Users.AnyAsync(u => u.Id == userId, cancellationToken) is false)
            throw new ResourceNotFoundException().WithData("Reason", "User not found.");
    }

    /// <summary>The user exists, and the claims will count for them.</summary>
    private async Task EnsureClaimsHoldFor(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        await EnsureUserExists(userId, cancellationToken);
        //#if (multitenant == true)

        // What is stored for the current tenant gives nothing to someone who isn't in it.
        if (claims.Any(claim => ClaimGrantRules.HoldsInEveryTenant(claim.ClaimType) is false))
            await EnsureUserIsMember(userId, cancellationToken);
        //#endif
    }

    /// <summary>The rows that hold the claim: one feature, or whatever number the quota has now, since the caller's page may show an earlier one.</summary>
    private IQueryable<UserClaim> StoredClaims(Guid userId, ClaimDto claim)
    {
        return UserClaimsOf(userId).Where(uc => uc.ClaimType == claim.ClaimType)
                                   .WhereIf(ClaimGrantRules.IsSingleValued(claim.ClaimType) is false, uc => uc.ClaimValue == claim.ClaimValue);
    }

    private IQueryable<UserClaim> UserClaimsOf(Guid userId)
    {
        //#if (multitenant == true)
        var tenantId = User.GetTenantId();
        var everyTenantClaimTypes = AppQuotas.All.Select(q => q.ClaimType).Where(ClaimGrantRules.HoldsInEveryTenant).ToArray();

        return DbContext.UserClaims.Where(uc => uc.UserId == userId
                                                && (uc.TenantId == tenantId || (uc.TenantId == null && everyTenantClaimTypes.Contains(uc.ClaimType))));
        //#endif
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (multitenant != true)
        return DbContext.UserClaims.Where(uc => uc.UserId == userId);
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
    }

    private UserClaim NewUserClaim(Guid userId, ClaimDto claim)
    {
        return new()
        {
            UserId = userId,
            ClaimType = claim.ClaimType,
            ClaimValue = claim.ClaimValue,
            //#if (multitenant == true)
            TenantId = ClaimGrantRules.HoldsInEveryTenant(claim.ClaimType) ? null : User.GetTenantId()
            //#endif
        };
    }
}
