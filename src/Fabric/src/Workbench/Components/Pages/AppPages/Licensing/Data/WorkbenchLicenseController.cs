using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Licensing.Data;

/// <summary>
/// The stand-in for the app's <see cref="ILicenseController"/>, for the License and Licenses pages: the teams of
/// <see cref="TenantSamples"/> the view's user may license a project for, and the licenses they hold, one in each state.
/// </summary>
public sealed class WorkbenchLicenseController(WorkbenchScenarioState scenarioState, IStringLocalizer<WorkbenchStrings> localizer)
    : WorkbenchStandIn(scenarioState, "licenses"), ILicenseController
{
    private const string SampleLicense = "bfl1.eyJwcm9qZWN0IjoieW91ci1hcHAifQ.c2FtcGxl";

    public Task<List<LicenseTeamDto>> GetTeams(CancellationToken cancellationToken)
        => Load("teams", () => TenantSamples.All(key => localizer[key]).Select(team => new LicenseTeamDto { Id = team.Id, Title = team.Title }).ToList(), () => [], cancellationToken);

    public Task<List<LicenseDto>> GetLicenses(CancellationToken cancellationToken)
        => Load("list", Licenses, () => [], cancellationToken);

    public Task<IssuedLicenseDto> Issue(IssueLicenseRequestDto request, CancellationToken cancellationToken)
        => Save(() => new IssuedLicenseDto
        {
            License = SampleLicense,
            ProjectName = request.Name,
            Plan = "free",
            Holder = TenantSamples.All(key => localizer[key]).FirstOrDefault(team => team.Id == request.TeamId)?.Title,
            IssuedOn = DateTimeOffset.UtcNow,
            ExpiresOn = DateTimeOffset.UtcNow.AddYears(1),
            ProjectId = Guid.NewGuid()
        }, cancellationToken);

    public Task<LicenseResponseDto> Trial(TrialLicenseRequestDto request, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task<LicenseResponseDto> Claim(string? code, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    private List<LicenseDto> Licenses()
    {
        var team = TenantSamples.All(key => localizer[key])[0];
        var now = DateTimeOffset.UtcNow;

        LicenseDto License(int number, string project, DateTimeOffset issuedOn, LicenseState state) => new()
        {
            Id = new(number, 0, 0, new byte[8]),
            TeamId = team.Id,
            TeamTitle = team.Title,
            ProjectId = new(number, 1, 0, new byte[8]),
            ProjectName = project,
            BitProjectId = new(number, 2, 0, new byte[8]),
            Plan = "free",
            FirstCommit = $"{number:x2}3f9c1e7a0b54d2e8c6a9f1b3d5e7c9a1b3d5e7f9",
            IssuedOn = issuedOn,
            ExpiresOn = issuedOn.AddYears(1),
            State = state,
            IssuedBy = "Yas",
            License = SampleLicense
        };

        return
        [
            License(1, "Your app", now.AddMonths(-2), LicenseState.InForce),
            License(2, "Field notes", now.AddMonths(-11).AddDays(-10), LicenseState.EndingSoon),
            License(3, "Bright cart", now.AddYears(-1).AddDays(-5), LicenseState.InGrace),
            License(4, "Ledger line", now.AddYears(-2), LicenseState.Ended)
        ];
    }
}
