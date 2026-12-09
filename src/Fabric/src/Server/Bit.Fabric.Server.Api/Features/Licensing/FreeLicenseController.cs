using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Licensing.Dtos;

namespace Bit.Fabric.Server.Api.Features.Licensing;

/// <summary>
/// The number of projects an account gets a free license for, which a global admin sees and changes on the Users page
/// (bitfabric-internal/specs/product.md, Some accounts get more free licenses).
/// </summary>
[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
[Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS), Authorize(Policy = AppFeatures.System.FreeLicenses_Manage)]
public partial class FreeLicenseController : AppControllerBase, IFreeLicenseController
{
    [AutoInject] private FreeLicenses freeLicenses = default!;

    [HttpGet("{userId}")]
    public Task<FreeLicensesDto> Get(Guid userId, CancellationToken cancellationToken) => freeLicenses.Of(userId, cancellationToken);

    [HttpPost]
    public async Task<FreeLicensesDto> Set(FreeLicensesDto request, CancellationToken cancellationToken)
    {
        if (await DbContext.Users.AnyAsync(user => user.Id == request.UserId, cancellationToken) is false)
            throw new ResourceNotFoundException(Localizer[nameof(AppStrings.UserNotFound)]);

        var grant = await DbContext.FreeLicenseGrants.FirstOrDefaultAsync(grant => grant.UserId == request.UserId, cancellationToken);

        if (request.Licenses is not { } licenses)
        {
            if (grant is not null)
            {
                grant.Version = request.Version;
                DbContext.FreeLicenseGrants.Remove(grant);
            }
        }
        else if (grant is null)
        {
            await DbContext.FreeLicenseGrants.AddAsync(new() { UserId = request.UserId, Licenses = licenses, GrantedOn = TimeProvider.GetUtcNow() }, cancellationToken);
        }
        else
        {
            grant.Licenses = licenses;
            grant.GrantedOn = TimeProvider.GetUtcNow();
            grant.Version = request.Version;
        }

        await DbContext.SaveChangesAsync(cancellationToken);

        return await freeLicenses.Of(request.UserId, cancellationToken);
    }
}
