//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;

namespace Boilerplate.Workbench.Components.Preview;

/// <summary>
/// A page as the app shows it: inside the app's own shell, on stand-ins of its server, or bare when the scenario turns the shell off. A page that isn't the app's has no shell at all.
/// </summary>
public partial class PreviewSurface
{
    /// <summary>Bumped by the app's SOFT_RESTART, which makes the shell and the page anew, as the app's Routes does.</summary>
    private int restarts;
    private readonly List<Action> unsubscribers = [];

    [AutoInject] private ThemeService themeService = default!;
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private TimeZoneService timeZoneService = default!;

    [Parameter] public WorkbenchPageInfo Page { get; set; } = default!;

    /// <summary>Draws the device's status bar over the top safe area, for previews of handheld devices.</summary>
    [Parameter] public bool ShowStatusBar { get; set; }

    [AutoInject] private SettingsSampleAccount account = default!;

    private bool isStateRestored;
    private UserDto? currentUser;
    private AppThemeType? currentTheme;
    private (WorkbenchAuthState, int)? followedUser;
    //#if (multitenant == true)

    [AutoInject] private AuthManager authManager = default!;
    [AutoInject] private WorkbenchDeviceStore deviceStore = default!;
    [AutoInject] private WorkbenchTenants tenants = default!;

    private TenantDto? currentTenant;
    private MarkupString? tenantAccentStyle;

    /// <summary>Its switches are the whole app's, without which the app's components hide what a tenant may turn off.</summary>
    private TenantProfileDto tenantProfile = new();

    private object? followedTenant;
    //#endif

    protected override void OnInitialized()
    {
        base.OnInitialized();

        unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.SOFT_RESTART, _ => InvokeAsync(() =>
        {
            restarts++;
            StateHasChanged();
        })));
        unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.THEME_CHANGED, theme => InvokeAsync(async () =>
        {
            currentTheme = (AppThemeType?)theme;
            StateHasChanged();
            await ReportScenario(Scenario with { Theme = currentTheme is AppThemeType.Dark ? WorkbenchThemeMode.Dark : WorkbenchThemeMode.Light });
        })));
        unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.PROFILE_UPDATED, _ => InvokeAsync(() =>
        {
            followedUser = null;
            StateHasChanged();
        })));
        //#if (multitenant == true)

        Subscribe(deviceStore);
        unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.TENANT_UPDATED, _ => InvokeAsync(StateHasChanged)));
        //#endif
    }

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        await WhenStateRestored();

        if (IsPrerendering)
            return;

        await timeZoneService.ApplyPreferredTimeZone();
        //#if (multitenant == true)
        // As in the app, it knows the tenant the view starts in, so it can tell a switch to another one, which restarts the page.
        await authManager.GetAuthenticationStateAsync();
        //#endif
        isStateRestored = true;
        StateHasChanged();

        currentTheme = await themeService.GetCurrentTheme();
    }

    /// <summary>The view's own user, whom the app's layout hands down too; read again once somebody else is signed in, or nobody.</summary>
    private void FollowTheUser()
    {
        // The account is saved with the view, so it's restored before it's read.
        if (isStateRestored is false || followedUser == (Scenario.Auth, Scenario.User)) return;

        followedUser = (Scenario.Auth, Scenario.User);
        currentUser = Scenario.Auth is WorkbenchAuthState.SignedOut ? null : account.User;
    }
    //#if (multitenant == true)

    /// <summary>New objects only when something of the tenant changed, as every component that takes them renders again with them.</summary>
    private void FollowTheTenant()
    {
        var current = tenants.Current;
        var profile = tenants.Profile;
        object state = (current?.Id, current?.Version, profile.LogoId
            //#if (signalR == true)
            , profile.AssistantName, profile.FeatureSwitches.AiChat, profile.FeatureSwitches.VoiceCalls
            //#endif
            );

        if (Equals(state, followedTenant)) return;

        followedTenant = state;
        currentTenant = current;
        tenantProfile = profile;
        tenantAccentStyle = TenantAccentStyle.Build(profile.AccentColor);
    }
    //#endif

    public override async ValueTask DisposeAsync()
    {
        unsubscribers.ForEach(unsubscribe => unsubscribe());

        await base.DisposeAsync();
    }
}
