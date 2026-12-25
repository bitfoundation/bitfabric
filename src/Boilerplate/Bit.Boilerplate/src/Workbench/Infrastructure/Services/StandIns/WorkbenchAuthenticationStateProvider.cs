//+:cnd:noEmit
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
//#if (multitenant == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// Signs the view in as the scenario's demo user, with the claims the app's server would issue (See WorkbenchClaims and
/// WorkbenchElevation), and tells the page when the scenario's sign-in changes, or the tenant it's in.
/// </summary>
public sealed class WorkbenchAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private readonly WorkbenchElevation elevation;
    private readonly WorkbenchScenarioState scenarioState;
    //#if (multitenant == true)
    private readonly WorkbenchTenants tenants;
    //#endif
    private (WorkbenchAuthState Auth, int User) shown;

    public WorkbenchAuthenticationStateProvider(WorkbenchScenarioState scenarioState, WorkbenchElevation elevation
        //#if (multitenant == true)
        , WorkbenchTenants tenants
        //#endif
        )
    {
        //#if (multitenant == true)
        this.tenants = tenants;
        tenants.Changed += OnTenantChanged;
        //#endif
        this.elevation = elevation;
        this.scenarioState = scenarioState;
        shown = (scenarioState.Scenario.Auth, scenarioState.Scenario.User);
        scenarioState.Changed += OnScenarioChanged;
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(CreateUser(scenarioState.Scenario)));

    private void OnScenarioChanged()
    {
        var current = (scenarioState.Scenario.Auth, scenarioState.Scenario.User);

        // Other scenario changes leave the user as is, so they don't re-run the page's authorization.
        if (current == shown)
            return;

        shown = current;
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    //#if (multitenant == true)
    private void OnTenantChanged() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

    //#endif
    private ClaimsPrincipal CreateUser(WorkbenchScenario scenario)
    {
        var claims = WorkbenchClaims.Of(scenario
            //#if (multitenant == true)
            , tenants.Current?.Id
            //#endif
            );

        if (claims is [])
            return new(new ClaimsIdentity());

        return new(new ClaimsIdentity([.. claims, .. ElevationClaims()], authenticationType: "Workbench"));
    }

    private IEnumerable<Claim> ElevationClaims() => elevation.ElevatedUntil is { } until
        ? [new(AppClaimTypes.ELEVATED_SESSION, until.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))]
        : [];

    public void Dispose()
    {
        scenarioState.Changed -= OnScenarioChanged;
        //#if (multitenant == true)
        tenants.Changed -= OnTenantChanged;
        //#endif
    }
}
