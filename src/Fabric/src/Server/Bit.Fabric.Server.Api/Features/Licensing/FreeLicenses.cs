namespace Bit.Fabric.Server.Api.Features.Licensing;

/// <summary>
/// How many projects an account gets a free license for (bitfabric-internal/specs/product.md, Some accounts get more free
/// licenses): the highest <see cref="AppClaimTypes.MAX_FREE_LICENSES"/> of its own and its User groups', in whichever team, the one an
/// admin group holds by its name included (See <see cref="AppQuotas.GetRoleImpliedQuotas"/>), or
/// <see cref="LicensingOptions.FreeLicenses"/> when none of them sets one. A project counts for the account that got its
/// first free license, in whichever team; a renewal, or a license for its new repository, counts nothing again, whoever gets it.
/// </summary>
public partial class FreeLicenses
{
    [AutoInject] private AppDbContext dbContext = default!;

    [AutoInject] private ServerApiSettings settings = default!;

    /// <summary>The number <paramref name="userId"/> gets, or <see cref="AppClaimTypes.UNLIMITED_FREE_LICENSES"/>.</summary>
    public async Task<int> Allowed(Guid userId, CancellationToken cancellationToken)
    {
        var values = (await dbContext.RoleClaims
            .Where(claim => claim.ClaimType == AppClaimTypes.MAX_FREE_LICENSES && dbContext.UserRoles.Any(member => member.RoleId == claim.RoleId && member.UserId == userId))
            .Select(claim => claim.ClaimValue)
            .Concat(dbContext.UserClaims.Where(claim => claim.ClaimType == AppClaimTypes.MAX_FREE_LICENSES && claim.UserId == userId).Select(claim => claim.ClaimValue))
            .ToArrayAsync(cancellationToken))
            .Select(value => int.Parse(value!, CultureInfo.InvariantCulture))
            .ToArray();

        var roleNames = await dbContext.UserRoles.Where(member => member.UserId == userId).Select(member => member.Role!.Name!).ToArrayAsync(cancellationToken);

        values = [.. values, .. AppQuotas.GetRoleImpliedQuotas(roleNames.Contains, settings).Where(implied => implied.Quota == AppQuotas.MaxFreeLicenses).Select(implied => implied.Value)];

        if (values.Contains(AppClaimTypes.UNLIMITED_FREE_LICENSES))
            return AppClaimTypes.UNLIMITED_FREE_LICENSES;

        return values.Length is 0 ? settings.Licensing.FreeLicenses : values.Max();
    }

    /// <summary>The projects, by the id in their bit.json, whose first free license in a team <paramref name="userId"/> got.</summary>
    public Task<Guid?[]> Used(Guid userId, CancellationToken cancellationToken)
    {
        var free = dbContext.IssuedLicenses.IgnoreQueryFilters().Where(license => license.Plan == LicenseSigner.FreePlan);

        return free.Where(license => license.IssuedByUserId == userId)
                   .Where(license => free.Where(other => other.ProjectId == license.ProjectId)
                                         .OrderBy(other => other.IssuedOn)
                                         .ThenBy(other => other.Id)
                                         .Select(other => other.IssuedByUserId)
                                         .FirstOrDefault() == userId)
                   .Select(license => license.Project!.BitProjectId)
                   .Distinct()
                   .ToArrayAsync(cancellationToken);
    }
}
