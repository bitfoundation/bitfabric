//+:cnd:noEmit
using System.Security.Claims;
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;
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
    private readonly WorkbenchDeviceStore deviceStore;
    //#endif
    private object shown;

    /// <summary>What the user's claims come from.</summary>
    private object Current => (scenarioState.Scenario.Auth, scenarioState.Scenario.User,
        scenarioState.Scenario.GetSwitch(SettingsSampleAccount.PrivilegedSwitch), scenarioState.Scenario.GetSwitch(SettingsSampleAccount.TwoFactorSwitch)
        //#if (multitenant == true)
        , tenants.Current?.Id
        //#endif
        );

    public WorkbenchAuthenticationStateProvider(WorkbenchScenarioState scenarioState, WorkbenchElevation elevation
        //#if (multitenant == true)
        , WorkbenchTenants tenants, WorkbenchDeviceStore deviceStore
        //#endif
        )
    {
        //#if (multitenant == true)
        this.tenants = tenants;
        this.deviceStore = deviceStore;
        tenants.Changed += OnChanged;
        // The tenant is saved with the view, so it's known once the store is restored.
        deviceStore.StateChanged += OnChanged;
        //#endif
        this.elevation = elevation;
        this.scenarioState = scenarioState;
        shown = Current;
        scenarioState.Changed += OnChanged;
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(CreateUser(scenarioState.Scenario)));

    private void OnChanged()
    {
        var current = Current;

        // Other changes leave the user as is, so they don't re-run the page's authorization.
        if (current.Equals(shown))
            return;

        shown = current;
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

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
        scenarioState.Changed -= OnChanged;
        //#if (multitenant == true)
        tenants.Changed -= OnChanged;
        deviceStore.StateChanged -= OnChanged;
        //#endif
    }
}
