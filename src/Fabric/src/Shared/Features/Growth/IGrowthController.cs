using Bit.Fabric.Shared.Features.Growth.Dtos;

namespace Bit.Fabric.Shared.Features.Growth;

/// <summary>
/// The growth page's figures: projects, Trials and Licenses over time, every team's together, counted in the database,
/// and the projects behind them, for global admins only (<see cref="AppFeatures.System.Growth_View"/>).
/// </summary>
[Route("api/v1/[controller]/[action]/")]
public interface IGrowthController : IAppController
{
    /// <summary>
    /// Every day's counts in <paramref name="timeZone"/> (an IANA or Windows id; UTC when it isn't one), and today's totals.
    /// Totals only: no project, team or account.
    /// </summary>
    [HttpGet("{?timeZone}"), AuthorizedApi]
    Task<GrowthDataDto> GetData(string? timeZone, CancellationToken cancellationToken);

    /// <summary>
    /// The projects made in <paramref name="period"/>, its days those of <paramref name="timeZone"/> as in
    /// <see cref="GetData"/>, newest first, <see cref="GrowthProjectsDto.PageSize"/> at a time past the
    /// <paramref name="skip"/> newest: the projects the Overview tab counts, CI's Trials left out the same way.
    /// </summary>
    [HttpGet("{period}/{?timeZone,skip}"), AuthorizedApi]
    Task<GrowthProjectsDto> GetProjects(GrowthPeriod period, string? timeZone, int? skip, CancellationToken cancellationToken);
}
