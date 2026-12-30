using Bit.Fabric.Client.Core.Components.Layout.Header;
using Bit.Fabric.Client.Core.Components.Pages.Status;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Client.Core.Components.Layout;

public partial class MainLayout : IAsyncDisposable
{
    private static readonly BitModalParameters ModalParameters = new() { Classes = new() { Root = "modal", Overlay = "modal-overlay" } };

    [CascadingParameter] public Task<AuthenticationState> AuthenticationStateTask { get; set; } = default!;


    [AutoInject] private Dom dom = default!;
    [AutoInject] private ClientCoreSettings clientCoreSettings = default!;
    [AutoInject] private Document document = default!;
    [AutoInject] private AuthManager authManager = default!;
    [AutoInject] private ThemeService themeService = default!;
    [AutoInject] private BitThemeNotifications bitThemeNotifications = default!;
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private IUserController userController = default!;
    [AutoInject] private ITenantController tenantController = default!;
    [AutoInject] private NavigationManager navigationManager = default!;
    [AutoInject] private IPublicStatusController publicStatusController = default!;
    [AutoInject] private BitExtraServices bitExtraServices = default!;
    [AutoInject] private ClientExceptionHandlerBase exceptionHandler = default!;
    [AutoInject] private ITelemetryContext telemetryContext = default!;
    [AutoInject] private JsonSerializerOptions jsonSerializerOptions = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
    [AutoInject] private IAuthorizationService authorizationService = default!;


    /// <summary>
    /// <inheritdoc cref="Parameters.IsOnline"/>
    /// </summary>
    [PersistentState] public bool? IsOnline { get; set; }

    /// <summary>
    /// The profile the page was prerendered with, so neither a team's logo and color nor what it may turn off disappears for a
    /// moment as the app takes the page over. Text, as a trimmed app reads no class from its state by reflection.
    /// </summary>
    [PersistentState] public string? PrerenderedTenantProfile { get; set; }

    private BitDir? currentDir;
    private bool? isIdentityPage;
    /// <summary>A customer's public status page, which has nothing of bit Fabric's own around it.</summary>
    private bool isStatusPage;
    private UserDto? currentUser;
    private bool isCurrentUserLoadFailed;
    private Func<Task>? RetryCurrentUser => isCurrentUserLoadFailed ? ReloadCurrentUser : null;
    private TenantDto? currentTenant;
    /// <summary>
    /// The team on screen: a status page's own, whoever visits it, with the logo and color the layout wears there, else the
    /// signed-in user's, whose profile brings no brand.
    /// </summary>
    private TenantProfileDto? TenantProfile
    {
        get;
        set
        {
            if (value?.AccentColor != field?.AccentColor)
            {
                tenantAccentStyle = TenantAccentStyle.Build(value?.AccentColor);
            }
            field = value;
        }
    }
    /// <summary>Built once for each color, as it takes a phone some milliseconds and the layout renders on every navigation.</summary>
    private MarkupString? tenantAccentStyle;
    /// <summary>The status page the address names, known before the router finds it; null on every other page.</summary>
    private string? statusPageSlug;
    private AppThemeType? currentTheme;
    private AppMenuSection[] menuSections = [];
    private RouteData? currentRouteData;
    private List<Action> unsubscribers = [];
    private CancellationTokenSource getCurrentUserCts = new();
    /// <summary>What <see cref="SetCurrentUser"/> loads last, which coming back online waits for rather than restarts.</summary>
    private Task currentUserLoads = Task.CompletedTask;
    private bool isReloadingCurrentUser;
    /// <summary>The app came back online again while <see cref="ReloadCurrentUser"/> ran, so it checks again once it's done.</summary>
    private bool isCurrentUserRecheckPending;

    /// <summary>
    /// Bumped by <see cref="ClientAppMessages.PROFILE_UPDATED"/>, whose payload can be the same <see cref="currentUser"/>
    /// instance changed in place (See ProfileSection), so a reference comparison wouldn't see the change.
    /// </summary>
    private int currentUserVersion;
    private object? renderedState;

    /// <summary>
    /// The head coordinator, the snack bar and the file save anchor show nothing at first, so an interactive
    /// render brings them in right after the page is first painted. A prerendered page keeps them in its html. The modal
    /// container isn't among them: AppClientCoordinator can open a dialog as the app starts (See SwitchToAccountInUrl).
    /// </summary>
    private bool partsDeferred;


    /// <summary>
    /// Compares everything this layout renders or cascades with what it last rendered. Each render of the layout offers new
    /// parameters to AppShell, so a render that would only repeat what is on screen is skipped.
    /// </summary>
    protected override bool ShouldRender()
    {
        object state = (Body, currentTenant, TenantProfile, currentDir, currentUser, currentUserVersion, isCurrentUserLoadFailed, currentTheme, currentRouteData, IsOnline, isIdentityPage, isStatusPage, menuSections, partsDeferred);

        if (Equals(state, renderedState))
            return false;

        renderedState = state;
        return true;
    }


    protected override async Task OnInitializedAsync()
    {
        partsDeferred = RendererInfo.IsInteractive;
        statusPageSlug = StatusPublicPage.SlugOf(navigationManager.GetUriPath());

        if (PrerenderedTenantProfile is not null)
        {
            TenantProfile = JsonSerializer.Deserialize(PrerenderedTenantProfile, jsonSerializerOptions.GetTypeInfo<TenantProfileDto>());
        }

        await base.OnInitializedAsync();

        SetCurrentDir();

        try
        {
            var inPrerenderSession = RendererInfo.IsInteractive is false;

            // During pre-rendering, if any API calls are made, the `isOnline` value will be set 
            // using PubSub's `ClientAppMessages.IS_ONLINE_CHANGED`, depending on the success 
            // or failure of the API call. However, if a pre-rendered page has no HTTP API call 
            // dependencies, its value remains null. 
            // Even though Server.Web and Server.Api may be deployed on different servers, 
            // we can still assume that if the client is displaying a pre-rendered result, it is online.
            if (inPrerenderSession)
            {
                IsOnline ??= true;
            }

            authManager.AuthenticationStateChanged += AuthManager_AuthenticationStateChanged;
            bitThemeNotifications.ThemeChanged += BitThemeNotifications_ThemeChanged;

            unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.THEME_CHANGED, async payload =>
            {
                if (payload is null) return;
                currentTheme = (AppThemeType)payload;
                StateHasChanged();
            }));

            unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.ROUTE_DATA_UPDATED, async payload =>
            {
                currentRouteData = (RouteData?)payload;
                SetRouteData();
                StateHasChanged();

                var slug = StatusPublicPage.SlugOf(navigationManager.GetUriPath());

                if (statusPageSlug == slug) return;

                // Into, out of or between status pages: the look is another team's, or the app's own again.
                statusPageSlug = slug;
                TenantProfile = null;
                await LoadStatusPageTeam();
                await LoadTenantProfile((await authManager.GetAuthenticationStateAsync()).User.GetTenantId(), getCurrentUserCts.Token);
                StateHasChanged();
            }));

            unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.IS_ONLINE_CHANGED, async payload =>
            {
                if (IsOnline == (bool?)payload)
                    return;
                var wasOffline = IsOnline is false;
                telemetryContext.IsOnline = IsOnline = (bool?)payload;
                await InvokeAsync(StateHasChanged);

                // Back online after the server couldn't be reached: what failed to load then, such as the signed-in
                // user's profile when the app was opened offline, would stay missing until the app is reloaded.
                // From offline only, as the first answer at start comes while the profile is still on its way.
                if (wasOffline && IsOnline is true)
                {
                    await InvokeAsync(() => Task.WhenAll(ReloadCurrentUser(), LoadStatusPageTeam()));
                }
            }));

            unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.PROFILE_UPDATED, async payload =>
            {
                if (payload is null) return;

                var updatedUser = payload is JsonElement jsonDocument
                    ? jsonDocument.Deserialize(jsonSerializerOptions.GetTypeInfo<UserDto>())! /* Message gets published from server through SignalR */
                    : (UserDto)payload;

                if (updatedUser.Id != currentUser?.Id) return;

                currentUser = updatedUser;
                currentUserVersion++;
                authManager.SetActiveAccountProfile(updatedUser);

                await InvokeAsync(StateHasChanged);
            }));

            unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.TENANT_UPDATED, _ => InvokeAsync(async () =>
            {
                currentTenant = await tenantController.GetCurrentTenant(getCurrentUserCts.Token);
                TenantProfile = await tenantController.GetProfile(getCurrentUserCts.Token);
                StateHasChanged();
            })));

            await Task.WhenAll(LoadStatusPageTeam(), SetCurrentUser(AuthenticationStateTask), SetCurrentThemeAndRootCssClasses());
        }
        catch (Exception exp)
        {
            exceptionHandler.Handle(exp);
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            // Stamps the booted culture onto <html> for the static hosts, whose index.html carries no lang/dir;
            // a no-op re-stamp on Server.Web, where App.razor already rendered the same values.
            await ApplyCultureToDocument();

            if (partsDeferred)
            {
                // A render asked for here would run in the same browser task as the first one, before the browser paints it.
                await Task.Delay(1);
                partsDeferred = false;
                StateHasChanged();
            }
        }
    }


    private async void AuthManager_AuthenticationStateChanged(Task<AuthenticationState> task)
    {
        try
        {
            await SetCurrentUser(task);
        }
        catch (Exception ex)
        {
            exceptionHandler.Handle(ex);
        }
        finally
        {
            await InvokeAsync(StateHasChanged);
        }
    }

    private async void BitThemeNotifications_ThemeChanged(object? sender, BitThemeChangedEventArgs e)
    {
        try
        {
            if (e.HasNewTheme is false) return;

            await InvokeAsync(() => themeService.ApplyTheme(e.NewTheme));
        }
        catch (Exception ex)
        {
            exceptionHandler.Handle(ex);
        }
    }

    private async Task SetCurrentThemeAndRootCssClasses()
    {
        currentTheme = await themeService.GetCurrentTheme();

        await bitExtraServices.AddRootCssClasses();
    }

    /// <summary>
    /// Loads again what <see cref="SetCurrentUser"/> couldn't load while the server was out of reach; it loads only what's
    /// missing. A load still on its way is waited for rather than restarted, as cancelling it would tell the app it's offline
    /// again. Coming back online once more while this runs, as when the profile's call fails and the tenant's then goes
    /// through, has it check again once it's done.
    /// </summary>
    private async Task ReloadCurrentUser()
    {
        if (isReloadingCurrentUser)
        {
            isCurrentUserRecheckPending = true;
            return;
        }

        isReloadingCurrentUser = true;
        try
        {
            do
            {
                isCurrentUserRecheckPending = false;

                try
                {
                    await currentUserLoads;
                }
                catch (Exception)
                {
                    // Handled where it was started; what it couldn't load is loaded below
                }

                try
                {
                    await SetCurrentUser(authManager.GetAuthenticationStateAsync());
                }
                catch (Exception exp)
                {
                    exceptionHandler.Handle(exp);
                }
            }
            while (isCurrentUserRecheckPending && IsOnline is true);
        }
        finally
        {
            isReloadingCurrentUser = false;
            isCurrentUserRecheckPending = false;
        }

        StateHasChanged();
    }

    private ClaimsPrincipal? lastAuthUser;
    private async Task SetCurrentUser(Task<AuthenticationState> task)
    {
        // A circuit reads the sign-in state from the browser's storage after its first render, which shows the signed-out sections meanwhile.
        if (task.IsCompleted is false && menuSections.Length is 0)
        {
            menuSections = await AppMenuSections.Create(localizer, authorizationService, clientCoreSettings, IAuthTokenProvider.Anonymous());
        }

        var authUser = (await task).User;

        // Assigned once complete: a render can happen while it's built, and AppShell compares the sections by reference.
        menuSections = await AppMenuSections.Create(localizer, authorizationService, clientCoreSettings, authUser);

        using var currentCts = getCurrentUserCts;
        getCurrentUserCts = new();
        await currentCts.TryCancel();

        if (authUser.IsAuthenticated() is false)
        {
            currentUser = null;
            isCurrentUserLoadFailed = false;
            currentTenant = null;
            await LoadTenantProfile(tenantId: null, getCurrentUserCts.Token);
        }
        else
        {
            if (currentUser?.Id != authUser.GetUserId())
            {
                // The last account's name would stay if the new one's details couldn't load.
                currentUser = null;
                currentTenant = null;
            }

            Task[] loads =
            [
                LoadCurrentUser(authUser, getCurrentUserCts.Token),
                SetCurrentTenantIfNeeded(authUser.GetTenantId(), getCurrentUserCts.Token),
                LoadTenantProfile(authUser.GetTenantId(), getCurrentUserCts.Token),
            ];

            await (currentUserLoads = Task.WhenAll(loads));
        }

        lastAuthUser = authUser;
    }

    private async Task LoadCurrentUser(ClaimsPrincipal authUser, CancellationToken cancellationToken)
    {
        if (currentUser is null || authUser.IsTheSame(lastAuthUser) is false)
        {
            try
            {
                currentUser = await userController.GetCurrentUser(cancellationToken);
                isCurrentUserLoadFailed = false;
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested is false)
            {
                isCurrentUserLoadFailed = true;
                throw;
            }

            authManager.SetActiveAccountProfile(currentUser);
        }
    }

    /// <summary>
    /// Resolves the tenant the user is currently signed into (shown in AppMenu).
    /// Switching, signing in/out and leaving a tenant all change the tenant claim, so re-resolving here keeps the display in sync.
    /// </summary>
    private async Task SetCurrentTenantIfNeeded(Guid? tenantId, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            currentTenant = null;
            return;
        }

        if (currentTenant?.Id == tenantId) return;

        currentTenant = await tenantController.GetCurrentTenant(cancellationToken);
    }

    /// <summary>
    /// Loads the settings of the user's team that the app reads. Without them the features a team may turn off stay hidden
    /// from its members (See FeatureView), so a failure isn't shown.
    /// </summary>
    private async Task LoadTenantProfile(Guid? tenantId, CancellationToken cancellationToken)
    {
        // The page's team, whoever visits it.
        if (statusPageSlug is not null) return;

        if (tenantId is null)
        {
            TenantProfile = null;
            return;
        }

        if (TenantProfile?.Id == tenantId) return;

        try
        {
            var profile = await tenantController.GetProfile(cancellationToken);

            if (statusPageSlug is null)
            {
                SetTenantProfile(profile);
            }
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            exceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    /// <summary>
    /// Loads the team of the status page on screen, whose logo and color the layout wears around it. It waits for no sign-in
    /// state, so prerendering asks for it along with the page's own data. Without it the page keeps the app's own look, so a
    /// failure isn't shown.
    /// </summary>
    private async Task LoadStatusPageTeam()
    {
        if (statusPageSlug is not { } slug || TenantProfile is not null) return;

        try
        {
            var profile = await publicStatusController.GetProfile(slug, default);

            if (statusPageSlug == slug)
            {
                SetTenantProfile(profile);
                StateHasChanged();
            }
        }
        catch (ResourceNotFoundException)
        {
            // The status page itself answers an address no page has.
        }
        catch (Exception exp)
        {
            exceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private void SetTenantProfile(TenantProfileDto profile)
    {
        TenantProfile = profile;

        if (RendererInfo.IsInteractive is false)
        {
            PrerenderedTenantProfile = JsonSerializer.Serialize(profile, jsonSerializerOptions.GetTypeInfo<TenantProfileDto>());
        }
    }

    private void SetCurrentDir()
    {
        currentDir = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? BitDir.Rtl : null;
    }

    /// <summary>
    /// Stamps the current culture's name and directionality onto the &lt;html&gt; element, so assistive technologies,
    /// css <c>:lang()</c> rules and the document's layout direction follow the rendered language.
    /// </summary>
    private async Task ApplyCultureToDocument()
    {
        if (CultureInfoManager.InvariantGlobalization || RendererInfo.IsInteractive is false) return;

        var culture = CultureInfo.CurrentUICulture;

        await using var html = await dom.DocumentElement();
        if (html is not null)
        {
            await html.SetAttribute("lang", culture.Name);
        }

        await document.SetDir(culture.TextInfo.IsRightToLeft ? DocumentDir.Rtl : DocumentDir.Ltr);
    }

    private void SetRouteData()
    {
        isStatusPage = currentRouteData?.PageType == typeof(StatusPublicPage);

        if (currentRouteData is null)
        {
            isIdentityPage = false;
            return;
        }

        var type = currentRouteData.PageType;

        if (type.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any())
        {
            isIdentityPage = false;
            return;
        }

        if (type.Namespace?.Contains("Client.Core.Components.Pages.Identity") is true)
        {
            isIdentityPage = true;
            return;
        }

        isIdentityPage = false;
    }


    public async ValueTask DisposeAsync()
    {
        if (getCurrentUserCts is not null)
        {
            await getCurrentUserCts.TryCancel();
        }

        authManager.AuthenticationStateChanged -= AuthManager_AuthenticationStateChanged;
        bitThemeNotifications.ThemeChanged -= BitThemeNotifications_ThemeChanged;

        unsubscribers.ForEach(us => us.Invoke());
    }
}
