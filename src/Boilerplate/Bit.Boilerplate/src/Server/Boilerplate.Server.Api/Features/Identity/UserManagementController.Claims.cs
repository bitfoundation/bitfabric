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
            .Select(role => new
            {
                role.Name,
                Claims = role.Claims.Select(rc => new ClaimDto { ClaimType = rc.ClaimType, ClaimValue = rc.ClaimValue }).ToList()
            })
            .ToListAsync(cancellationToken);

        return new()
        {
            Claims = claims,
            GroupClaims = [.. roles.SelectMany(role => ClaimGrantRules.ImpliedBy(role.Name, role.Claims)
                                                      .Select(c => new UserGroupClaimDto { RoleName = role.Name, ClaimType = c.ClaimType, ClaimValue = c.ClaimValue }))]
        };
    }

    [HttpPost("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task AddClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        await EnsureUserExists(userId, cancellationToken);

        claimGrantRules.EnsureCallerCanGrant(User, claims);

        ClaimGrantRules.EnsureSingleValuedClaimsAreNotRepeated(claims);

        foreach (var claimType in ClaimGrantRules.SingleValuedClaimTypesIn(claims))
        {
            if (await UserClaimsOf(userId).AnyAsync(uc => uc.ClaimType == claimType, cancellationToken))
                throw new BadRequestException().WithData("Reason", $"The user already has a '{claimType}' claim. Use UpdateClaims to change its value.");
        }

        var duplicatePairInRequest = claims.GroupBy(c => (c.ClaimType, c.ClaimValue)).FirstOrDefault(g => g.Count() > 1);

        if (duplicatePairInRequest is not null)
            throw new BadRequestException().WithData("Reason", $"The claim '{duplicatePairInRequest.Key.ClaimType}' with value '{duplicatePairInRequest.Key.ClaimValue}' is listed more than once.");

        foreach (var claim in claims)
        {
            if (await UserClaimsOf(userId).AnyAsync(uc => uc.ClaimType == claim.ClaimType && uc.ClaimValue == claim.ClaimValue, cancellationToken))
                throw new BadRequestException().WithData("Reason", $"The user already has the claim '{claim.ClaimType}' with value '{claim.ClaimValue}'.");
        }

        await DbContext.UserClaims.AddRangeAsync(claims.Select(claim => NewUserClaim(userId, claim)), cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    [HttpPost("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task UpdateClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        await EnsureUserExists(userId, cancellationToken);

        claimGrantRules.EnsureCallerCanGrant(User, claims);

        ClaimGrantRules.EnsureSingleValuedClaimsAreNotRepeated(claims);

        await DbContext.UserClaims.AddRangeAsync(claims.Select(claim => NewUserClaim(userId, claim)), cancellationToken);

        await DbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await DbContext.Database.BeginTransactionAsync(cancellationToken);

            foreach (var claim in claims)
            {
                var existing = ClaimGrantRules.IsSingleValued(claim.ClaimType)
                    ? UserClaimsOf(userId).Where(uc => uc.ClaimType == claim.ClaimType)
                    : UserClaimsOf(userId).Where(uc => uc.ClaimType == claim.ClaimType && uc.ClaimValue == claim.ClaimValue);

                await existing.ExecuteDeleteAsync(cancellationToken);
            }

            await DbContext.SaveChangesAsync(cancellationToken); // Saves the claims added above.

            await transaction.CommitAsync(cancellationToken);
        });
    }

    [HttpPost("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task DeleteClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        await EnsureUserExists(userId, cancellationToken);

        claimGrantRules.EnsureCallerCanRevoke(User, claims);

        foreach (var claim in claims)
        {
            await UserClaimsOf(userId).Where(uc => uc.ClaimType == claim.ClaimType && uc.ClaimValue == claim.ClaimValue)
                                      .ExecuteDeleteAsync(cancellationToken);
        }
    }

    private async Task EnsureUserExists(Guid userId, CancellationToken cancellationToken)
    {
        //#if (multitenant == true)
        await EnsureUserIsInCurrentTenant(userId, cancellationToken);
        //#endif

        if (await DbContext.Users.AnyAsync(u => u.Id == userId, cancellationToken) is false)
            throw new ResourceNotFoundException().WithData("Reason", "User not found.");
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
