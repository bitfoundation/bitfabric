using Bit.Fabric.Shared.Features.Licensing.Dtos;

namespace Bit.Fabric.Shared.Features.Licensing;

/// <summary>
/// How many projects an account gets a free license for: the default every account gets, or the number a global admin
/// gave it (<see cref="AppFeatures.System.FreeLicenses_Manage"/>).
/// </summary>
[Route("api/v1/[controller]/[action]/"), AuthorizedApi]
public interface IFreeLicenseController : IAppController
{
    [HttpGet("{userId}")]
    Task<FreeLicensesDto> Get(Guid userId, CancellationToken cancellationToken);

    /// <summary>Gives the account <see cref="FreeLicensesDto.Licenses"/>; the licenses it already has stay, and renew.</summary>
    [HttpPost]
    Task<FreeLicensesDto> Set(FreeLicensesDto request, CancellationToken cancellationToken);
}
