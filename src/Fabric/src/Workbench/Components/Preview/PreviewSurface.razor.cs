using Bit.Fabric.Client.Core.Components.Layout.Header;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Shared.Features.Tenants.Dtos;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Settings.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Workbench.Components.Preview;

/// <summary>
/// A page as the app shows it: inside the app's own shell, on stand-ins of its server, or bare when the scenario turns the shell off. A page that isn't the app's has no shell at all.
/// </summary>
public partial class PreviewSurface
{
    [Parameter] public WorkbenchPageInfo Page { get; set; } = default!;

    /// <summary>Draws the device's status bar over the top safe area, for previews of handheld devices.</summary>
    [Parameter] public bool ShowStatusBar { get; set; }

    [AutoInject] private AuthManager authManager = default!;
    [AutoInject] private WorkbenchTenants tenants = default!;
    [AutoInject] private ThemeService themeService = default!;
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private SettingsSampleAccount account = default!;
    [AutoInject] private TimeZoneService timeZoneService = default!;
    [AutoInject] private WorkbenchDeviceStore deviceStore = default!;
    [AutoInject] private Bit.Fabric.Client.Core.ClientCoreSettings settings = default!;
    [AutoInject] private AuthenticationStateProvider authenticationStateProvider = default!;

    /// <summary>Bumped by the app's SOFT_RESTART, which makes the shell and the page anew, as the app's Routes does.</summary>
    private int restarts;
    private bool isStateRestored;
    private UserDto? currentUser;
    private AppThemeType? currentTheme;
    private AppMenuSection[] menuSections = [];
    private (WorkbenchAuthState, int)? followedUser;
    private readonly List<Action> unsubscribers = [];

    /// <summary>The whole app's switches for the sample team, without which the app's components hide what a team may turn off.</summary>
    private TenantProfileDto TenantProfile => field?.Id == tenants.Current.Id ? field : field = new() { Id = tenants.Current.Id, FeatureSwitches = settings.FeatureSwitches };

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        Subscribe(deviceStore);
        authenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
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

        await SetMenuSections(authenticationStateProvider.GetAuthenticationStateAsync());
        await WhenStateRestored();

        if (IsPrerendering)
            return;

        await timeZoneService.ApplyPreferredTimeZone();
        // As in the app, it knows the team the view starts in, so it can tell a switch to another one, which restarts the page.
        await authManager.GetAuthenticationStateAsync();
        isStateRestored = true;
        StateHasChanged();

        currentTheme = await themeService.GetCurrentTheme();
    }

    private void OnAuthenticationStateChanged(Task<AuthenticationState> task) => _ = InvokeAsync(async () =>
    {
        await SetMenuSections(task);
        StateHasChanged();
    });

    /// <summary>The app's sections for the view's user, each page marked by its address here too.</summary>
    private async Task SetMenuSections(Task<AuthenticationState> task)
    {
        var sections = await AppMenuSections.Create(AppLocalizer, AuthorizationService, settings, (await task).User);

        menuSections = [.. sections.Select(section => section with
        {
            Links = [.. section.Links.Select(link => link.NewTab ? link : link with { Urls = [.. link.Urls, .. WorkbenchUrls.PreviewOf(link.Url, NavigationManager)] })]
        })];
    }

    /// <summary>The view's own user, whom the app's layout hands down too; read again once somebody else is signed in, or nobody.</summary>
    private void FollowTheUser()
    {
        // The account is saved with the view, so it's restored before it's read.
        if (isStateRestored is false || followedUser == (Scenario.Auth, Scenario.User)) return;

        followedUser = (Scenario.Auth, Scenario.User);
        currentUser = Scenario.Auth is WorkbenchAuthState.SignedOut ? null : account.User;
    }

    public override async ValueTask DisposeAsync()
    {
        authenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;
        unsubscribers.ForEach(unsubscribe => unsubscribe());

        await base.DisposeAsync();
    }
}
