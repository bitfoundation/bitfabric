//+:cnd:noEmit
//#if (notification == true)
using Boilerplate.Shared.Features.PushNotification;
//#endif
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Layout.Header;

public partial class AppMenu
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [CascadingParameter] public UserDto? CurrentUser { get; set; }

    /// <summary>
    /// <inheritdoc cref="Parameters.IsOnline"/>
    /// </summary>
    [CascadingParameter(Name = Parameters.IsOnline)] public bool? IsOnline { get; set; }


    [AutoInject] private ThemeService themeService = default!;
    [AutoInject] private CultureService cultureService = default!;
    [AutoInject] private IUserController userController = default!;
    [AutoInject] private SignInModalService signInModalService = default!;
    [AutoInject] private AccountSwitchService accountSwitchService = default!;
    //#if (module == "Sales")
    [AutoInject] private IAppUpdateService appUpdateService = default!;
    //#endif
    //#if (notification == true)
    [AutoInject] private IPushNotificationService pushNotificationService = default!;
    [AutoInject] private IPushNotificationController pushNotificationController = default!;
    //#elseif (signalR == true)
    [AutoInject] private Notification notification = default!;
    //#endif
    //#if (signalR == true || notification == true)
    [AutoInject] private NotificationPreferenceService notificationPreferenceService = default!;
    //#endif


    private bool isOpen;
    private bool showCultures;
    private bool isPinSupported;
    private bool isSignOutConfirmOpen;
    private bool isSignOutConfirmRendered;
    private DeviceUserSessionDto[] otherUserSessions = [];
    private BitChoiceGroupItem<string>[] cultures = default!;
    private string? themeChoice;
    private BitButtonGroupItem[] themeChoices = default!;
    //#if (signalR == true || notification == true)
    private bool notificationsEnabled;
    //#endif
    //#if (notification == true)
    private bool pushNotificationsBlocked;
    //#endif
    //#if (multitenant == true)
    private bool showTenants;
    private bool isGlobalAdmin;
    private bool tenantsFailed;
    private Guid? currentTenantId;
    private List<TenantDto>? tenants;
    //#endif

    private bool ShowMainMenu =>
        showCultures is false
        //#if (multitenant == true)
        && showTenants is false
        //#endif
        ;


    private string? ProfileImageUrl => CurrentUser?.GetProfileImageUrl(AbsoluteServerAddress);

    private string AccountMenuLabel => CurrentUser is null
        ? Localizer[nameof(AppStrings.AccountMenuTitle)].Value
        : $"{CurrentUser.DisplayName}, {Localizer[nameof(AppStrings.AccountMenuTitle)]}";


    /// <summary>
    /// MainLayout cascades CurrentUser, so each of its renders would re-render this menu as well.
    /// </summary>
    protected override object? GetParametersRenderKey()
        => (CurrentDir, IsOnline, AuthenticationStateTask,
            CurrentUser?.Id, CurrentUser?.DisplayName, CurrentUser?.Email, CurrentUser?.PhoneNumber, CurrentUser?.HasProfileImage, CurrentUser?.Version);

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        NavigationManager.LocationChanged += NavigationManager_LocationChanged;

        themeChoices =
        [
            new() { Key = BitThemeName.System.Value, IconName = BitIconName.System, Text = Localizer[nameof(AppStrings.SameAsDevice)], Title = Localizer[nameof(AppStrings.SameAsDevice)] },
            new() { Key = AppThemePresets.Light, IconName = BitIconName.Sunny, Text = Localizer[nameof(AppStrings.Light)], Title = Localizer[nameof(AppStrings.Light)] },
            new() { Key = AppThemePresets.Dark, IconName = BitIconName.ClearNight, Text = Localizer[nameof(AppStrings.Dark)], Title = Localizer[nameof(AppStrings.Dark)] }
        ];

        if (CultureInfoManager.InvariantGlobalization is false)
        {
            cultures = CultureInfoManager.SupportedCultures
                              .Select(sc => new BitChoiceGroupItem<string> { Value = sc.Culture.Name, Text = sc.DisplayName })
                              .ToArray();
        }
    }

    private void NavigationManager_LocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (isOpen is false) return;

        CloseMenu(); // The device's back button changes the page, and the menu would stay over the next one.
        StateHasChanged();
    }

    private async Task OnCultureChanged(string? cultureName)
    {
        await cultureService.ChangeCulture(cultureName);
    }

    //#if (signalR == true || notification == true)
    /// <summary>Push is not implemented on Windows and Linux. In-app messages (signalR) reach every platform.</summary>
    private static bool HasPush => AppPlatform.IsWindows is false && AppPlatform.IsLinux is false;

    /// <summary>
    /// The switch shows the device's choice, which covers in-app messages too, so a push the platform refuses is
    /// called out under it rather than turning it off.
    /// </summary>
    private async Task RefreshNotificationsState()
    {
        notificationsEnabled = await notificationPreferenceService.IsEnabled();
        //#if (notification == true)
        pushNotificationsBlocked = notificationsEnabled
                                   && HasPush
                                   && await pushNotificationService.IsAvailable(CurrentCancellationToken) is false;
        //#endif

        StateHasChanged();
    }

    private async Task ToggleNotifications()
    {
        var enable = notificationsEnabled is false;

        if (enable)
        {
            // Asked first, so the prompt is still tied to the click that got us here.
            //#if (notification == true)
            if (HasPush)
            {
                await pushNotificationService.RequestPermission(CurrentCancellationToken);
            }
            //#else
            if (await notification.IsSupported())
            {
                await notification.RequestPermission();
            }
            //#endif
        }

        // Stored either way: the permission decides whether a push can be delivered, not whether the user wants
        // notifications, and in-app messages need no permission at all.
        await notificationPreferenceService.SetEnabled(enable);

        try
        {
            //#if (notification == true)
            if (enable)
            {
                await pushNotificationService.Subscribe(CurrentCancellationToken);
            }
            else
            {
                await pushNotificationService.Unsubscribe(CurrentCancellationToken);
            }
            //#endif
        }
        finally
        {
            await RefreshNotificationsState(); // A push that fails leaves the switch on what is stored.
        }

        await ConfirmNotifications(enable);
    }

    /// <summary>
    /// Tells the server what the switch now says, and the server answers with the welcome notification that proves
    /// the setup works. A later sign-in on this device gets the same choice through UpdateSession, silently.
    /// </summary>
    private async Task ConfirmNotifications(bool enabled)
    {
        var user = (await AuthenticationStateTask).User;

        if (user.IsAuthenticated())
        {
            await userController.SetNotificationEnabled(enabled, CurrentCancellationToken);
            return;
        }

        //#if (notification == true)
        // Signed out there is no session to store the choice on, and turning the switch off has just deleted the
        // subscription, so only an enable the platform accepted has anything left to say. Windows and Linux have no push to test.
        if (enabled is false || pushNotificationsBlocked || HasPush is false)
            return;

        var subscription = await pushNotificationService.GetSubscription(CurrentCancellationToken);

        if (subscription?.DeviceId is null)
            return;

        await pushNotificationController.TestPushNotificationSetup(subscription, CurrentCancellationToken);
        //#endif
    }
    //#endif

    private async Task OnTimeZoneChanged(string? timeZoneId)
    {
        if (string.IsNullOrEmpty(timeZoneId) || BitTimeZones.Find(timeZoneId) == BitTimeZones.Find(TimeZoneService.CurrentTimeZone)) return;

        await TimeZoneService.ChangeTimeZone(timeZoneId);
    }

    //#if (multitenant == true)
    private async Task ShowTenants()
    {
        showTenants = true;
        await LoadTenants();
    }

    /// <summary>Loaded each time the panel opens, as a tenant can invite or disable the user meanwhile.</summary>
    private async Task LoadTenants()
    {
        tenants = null;
        tenantsFailed = false;

        try
        {
            var user = (await AuthenticationStateTask).User;
            currentTenantId = user.GetTenantId();
            isGlobalAdmin = await AuthorizationService.IsAuthorized(user, AppFeatures.Management.Tenant_Manage_Global);
            tenants = await userController.GetTenants(CurrentCancellationToken);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            tenantsFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private async Task SwitchTenant(TenantDto tenant)
    {
        try
        {
            // Switching calls the refresh token api that stores the new tenant id in the token's claims (See IdentityController.Refresh).
            await AuthManager.SwitchTenant(tenant.Id, CurrentCancellationToken);
        }
        finally
        {
            CloseMenu(); // A switch that fails leaves the menu closed rather than sitting on the tenant panel behind the error.
        }
    }
    //#endif

    private async Task ChooseTheme(string? theme)
    {
        if (theme is null) return;

        themeChoice = theme;
        await themeService.ChooseTheme(theme);
    }

    private async Task GoToProfile()
    {
        CloseMenu();
        NavigationManager.NavigateTo($"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}");
    }

    /// <summary>
    /// Re-reads whatever the menu shows that can go stale while it is closed. The notification permission is the one
    /// that matters: it changes in the browser's or the OS's own settings, and nothing tells the app when. It is
    /// first read here too, rather than after the menu's first render, which falls in the app's start.
    /// </summary>
    private async Task OnDropMenuOpen()
    {
        otherUserSessions = await AuthManager.GetOtherUserSessions();
        isPinSupported = await AuthManager.IsPinSupported();
        themeChoice = await themeService.GetChosenTheme();

        //#if (signalR == true || notification == true)
        await RefreshNotificationsState();
        //#endif
    }

    /// <summary>
    /// Closes the menu and resets its sub panels, so it reopens on the main menu rather than on whichever
    /// sub panel was open when it was closed. BitDropMenu only raises OnDismiss when it closes itself
    /// (a click on the overlay or on the trigger); assigning the bound IsOpen from code does not.
    /// </summary>
    private void CloseMenu()
    {
        isOpen = false;
        OnDropMenuDismiss();
    }

    private void OnDropMenuDismiss()
    {
        showCultures = false;
        //#if (multitenant == true)
        showTenants = false;
        //#endif
    }


    protected override async ValueTask DisposeAsync(bool disposing)
    {
        NavigationManager.LocationChanged -= NavigationManager_LocationChanged;

        await base.DisposeAsync(disposing);
    }

    private async Task ModalSignIn()
    {
        CloseMenu();
        await signInModalService.SignIn();
    }

    private async Task SwitchAccount(DeviceUserSessionDto userSession)
    {
        CloseMenu();
        await accountSwitchService.Switch(userSession);
    }

    private async Task Lock()
    {
        CloseMenu();
        await accountSwitchService.Lock(CurrentCancellationToken);
    }

    private async Task AddAccount()
    {
        CloseMenu();

        if (await signInModalService.SignIn())
        {
            PubSubService.Publish(ClientAppMessages.SOFT_RESTART);
        }
    }

    //#if (module == "Sales")
    private async Task UpdateApp()
    {
        await appUpdateService.ForceUpdate();
    }
    //#endif
}
