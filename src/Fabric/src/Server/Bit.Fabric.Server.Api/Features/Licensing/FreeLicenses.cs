using Bit.Fabric.Server.Api.Features.Licensing.Models;
using Bit.Fabric.Shared.Features.Licensing.Dtos;

namespace Bit.Fabric.Server.Api.Features.Licensing;

/// <summary>
/// How many projects an account gets a free license for (bitfabric-internal/specs/product.md, Some accounts get more free
/// licenses): <see cref="LicensingOptions.FreeLicenses"/>, or the number a global admin gave it. A project counts for the
/// account that got its first free license, in whichever team; a renewal, or a license for its new repository, counts
/// nothing again, whoever gets it.
/// </summary>
public partial class FreeLicenses
{
    [AutoInject] private AppDbContext dbContext = default!;

    [AutoInject] private ServerApiSettings settings = default!;

    public async Task<FreeLicensesDto> Of(Guid userId, CancellationToken cancellationToken)
    {
        var grant = await dbContext.FreeLicenseGrants.AsNoTracking().FirstOrDefaultAsync(grant => grant.UserId == userId, cancellationToken);

        return new()
        {
            UserId = userId,
            Licenses = grant?.Licenses,
            Default = settings.Licensing.FreeLicenses,
            Used = await Used(userId, cancellationToken),
            Version = grant?.Version ?? 0
        };
    }

    /// <summary>The projects whose first free license <paramref name="userId"/> got.</summary>
    private Task<int> Used(Guid userId, CancellationToken cancellationToken)
    {
        var free = dbContext.IssuedLicenses.IgnoreQueryFilters().Where(license => license.Plan == LicenseSigner.FreePlan);

        return free.Where(license => license.IssuedByUserId == userId)
                   .Select(license => license.ProjectId)
                   .Distinct()
                   .CountAsync(project => free.Where(license => license.ProjectId == project)
                                              .OrderBy(license => license.IssuedOn)
                                              .ThenBy(license => license.Id)
                                              .Select(license => license.IssuedByUserId)
                                              .FirstOrDefault() == userId, cancellationToken);
    }
}
