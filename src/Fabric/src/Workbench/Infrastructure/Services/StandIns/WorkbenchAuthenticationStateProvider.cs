using System.Security.Claims;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Settings.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// Signs the view in as the scenario's demo user, with the claims the app's server would issue (See WorkbenchClaims and
/// WorkbenchElevation), and tells the page when the scenario's sign-in changes, or the tenant it's in.
/// </summary>
public sealed class WorkbenchAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private readonly WorkbenchElevation elevation;
    private readonly WorkbenchScenarioState scenarioState;
    private readonly WorkbenchDeviceStore deviceStore;
    private readonly WorkbenchTenants tenants;
    private object shown;

    /// <summary>What the user's claims come from.</summary>
    private object Current => (scenarioState.Scenario.Auth, scenarioState.Scenario.User, tenants.Current.Id,
        scenarioState.Scenario.GetSwitch(SettingsSampleAccount.PrivilegedSwitch), scenarioState.Scenario.GetSwitch(SettingsSampleAccount.TwoFactorSwitch));

    public WorkbenchAuthenticationStateProvider(WorkbenchScenarioState scenarioState, WorkbenchElevation elevation, WorkbenchDeviceStore deviceStore, WorkbenchTenants tenants)
    {
        this.elevation = elevation;
        this.scenarioState = scenarioState;
        this.deviceStore = deviceStore;
        this.tenants = tenants;
        shown = Current;
        scenarioState.Changed += OnChanged;
        deviceStore.StateChanged += OnChanged;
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
        var claims = WorkbenchClaims.Of(scenario, tenants.Current.Id);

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
        deviceStore.StateChanged -= OnChanged;
    }
}
