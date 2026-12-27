using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Shared.Features.Tenants.Dtos;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Settings.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;

namespace Bit.Fabric.Workbench.Components.Preview;

/// <summary>
/// A page as the app shows it: inside the app's chrome, or bare when the scenario turns the chrome off. A page that isn't the app's has no chrome at all.
/// </summary>
public partial class PreviewSurface
{
    [Parameter] public WorkbenchPageInfo Page { get; set; } = default!;

    /// <summary>Draws the device's status bar over the top safe area, for previews of handheld devices.</summary>
    [Parameter] public bool ShowStatusBar { get; set; }

    [AutoInject] private SettingsSampleAccount account = default!;

    private bool isStateRestored;
    private UserDto? currentUser;
    private (WorkbenchAuthState, int)? followedUser;

    [AutoInject] private Bit.Fabric.Client.Core.ClientCoreSettings settings = default!;

    /// <summary>The team whose data the pages show, which those about one team name.</summary>
    private TenantDto CurrentTenant => field ??= TenantSamples.All(key => Localizer[key])[0];

    /// <summary>The whole app's switches for the sample team, without which the app's components hide what a team may turn off.</summary>
    private TenantProfileDto TenantProfile => field ??= new() { Id = WorkbenchClaims.TenantId, FeatureSwitches = settings.FeatureSwitches };

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        await WhenStateRestored();

        isStateRestored = IsPrerendering is false;
    }

    /// <summary>The view's own user, whom the app's layout hands down too; read again once somebody else is signed in, or nobody.</summary>
    private void FollowTheUser()
    {
        // The account is saved with the view, so it's restored before it's read.
        if (isStateRestored is false || followedUser == (Scenario.Auth, Scenario.User)) return;

        followedUser = (Scenario.Auth, Scenario.User);
        currentUser = Scenario.Auth is WorkbenchAuthState.SignedOut ? null : account.User;
    }
}
