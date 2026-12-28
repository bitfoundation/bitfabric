using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Shared.Features.Tenants.Dtos;
using Bit.Fabric.Shared.Infrastructure.Exceptions;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;
using Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Licensing.Data;

/// <summary>
/// The stand-in for the app's <see cref="ILicenseController"/>, for the License and Licenses pages: the teams of
/// <see cref="TenantSamples"/> the view's user may license a project for, as many as the Teams switch says, a license or the
/// refusal of an account that has used its free one, and the licenses the teams hold, one in each state.
/// </summary>
public sealed class WorkbenchLicenseController(WorkbenchScenarioState scenarioState, MonitoringSampleWorld world, IStringLocalizer<WorkbenchStrings> localizer)
    : WorkbenchStandIn(scenarioState, "licenses"), ILicenseController
{
    public const string TeamsSwitch = "teams";
    public const string SeveralTeams = "several";
    public const string NoTeam = "none";

    public const string FreeLicenseSwitch = "free";
    public const string FreeLicenseUsed = "used";

    /// <summary>As long as a real one, with all it says, so the boxes that show it wrap as they do in the app; no key signed it.</summary>
    private const string SampleLicense = "bfl1.eyJ2IjoxLCJwcm9qZWN0IjoiN2MxZjBiNTItM2Q2ZS00YThmLTliMjEtNWU0ZDhjN2E2ZjEwIiwibmFtZSI6IllvdXJBcHAiLCJjb21taXQiOiI0YmUxZjBjOWQyN2E1NTM4ZTZhMWMwNGY3YjkyZDNlODVhNmMxZjA3IiwicGxhbiI6ImZyZWUiLCJob2xkZXIiOiJZb3VyIHN0b3JlIiwiaXNzdWVkIjoiMjAyNi0xMi0yOFQwOTowMDowMFoiLCJleHBpcmVzIjoiMjAyNy0xMi0yOFQwOTowMDowMFoifQ.QSBzYW1wbGUgb2YgdGhlIFdvcmtiZW5jaDogbm8ga2V5IHNpZ25lZCBpdCwgc28gYml0IHJlZnVzZXMgaXQuLg";

    /// <summary>The store, then the head office too, as if its invitation were accepted: the server names only teams the user has joined.</summary>
    private IEnumerable<TenantDto> Teams() => TenantSamples.All(key => localizer[key]).Take(ScenarioState.Scenario.GetSwitch(TeamsSwitch) switch { NoTeam => 0, SeveralTeams => 2, _ => 1 });

    public Task<List<LicenseTeamDto>> GetTeams(Guid? project, CancellationToken cancellationToken)
        => Load("teams", () => Teams().Select(team => new LicenseTeamDto { Id = team.Id, Title = team.Title }).ToList(), () => [], cancellationToken);

    public Task<List<LicenseDto>> GetLicenses(CancellationToken cancellationToken)
        => Load("list", Licenses, () => [], cancellationToken);

    public Task<IssuedLicenseDto> Issue(IssueLicenseRequestDto request, CancellationToken cancellationToken)
        => Save(() => ScenarioState.Scenario.GetSwitch(FreeLicenseSwitch) is FreeLicenseUsed
            ? throw new ConflictException(new LocalizedString(nameof(AppStrings.LicenseFreeLicenseUsed), AppStrings.LicenseFreeLicenseUsed))
            : new IssuedLicenseDto
            {
                License = SampleLicense,
                ProjectName = request.Name,
                Plan = "free",
                Holder = Teams().FirstOrDefault(team => team.Id == request.TeamId)?.Title ?? world.NewTeamTitle,
                IssuedOn = DateTimeOffset.UtcNow,
                ExpiresOn = DateTimeOffset.UtcNow.AddYears(1),
                ProjectId = Guid.NewGuid()
            }, cancellationToken);

    public Task<LicenseResponseDto> Trial(TrialLicenseRequestDto request, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task<LicenseResponseDto> Claim(string? code, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    private List<LicenseDto> Licenses()
    {
        var teams = TenantSamples.All(key => localizer[key]);
        var now = DateTimeOffset.UtcNow;

        LicenseDto License(int number, TenantDto team, string project, DateTimeOffset issuedOn, LicenseState state) => new()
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
            License(1, teams[0], "Your app", now.AddMonths(-2), LicenseState.InForce),
            License(2, teams[0], "Field notes", now.AddMonths(-11).AddDays(-10), LicenseState.EndingSoon),
            License(3, teams[0], "Bright cart", now.AddYears(-1).AddDays(-5), LicenseState.InGrace),
            License(4, teams[1], "Ledger line", now.AddYears(-2), LicenseState.Ended)
        ];
    }
}
