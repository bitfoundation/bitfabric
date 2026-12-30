//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Layout;

public partial class MainLayout : IAsyncDisposable
{
    private static readonly BitModalParameters ModalParameters = new() { Classes = new() { Root = "modal", Overlay = "modal-overlay" } };
    //#if (multitenant == true)

    /// <summary>How long a prerendered page waits for the tenant's profile, which a page such as Terms asks the api for alone.</summary>
    private static readonly TimeSpan tenantProfilePrerenderTimeout = TimeSpan.FromSeconds(5);
    //#endif

    [CascadingParameter] public Task<AuthenticationState> AuthenticationStateTask { get; set; } = default!;


    [AutoInject] private Dom dom = default!;
    [AutoInject] private Document document = default!;
    [AutoInject] private AuthManager authManager = default!;
    [AutoInject] private ThemeService themeService = default!;
    [AutoInject] private BitThemeNotifications bitThemeNotifications = default!;
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private IUserController userController = default!;
    //#if (multitenant == true)
    [AutoInject] private ITenantController tenantController = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
    //#endif
    [AutoInject] private BitExtraServices bitExtraServices = default!;
    [AutoInject] private ClientExceptionHandlerBase exceptionHandler = default!;
    [AutoInject] private ITelemetryContext telemetryContext = default!;
    [AutoInject] private JsonSerializerOptions jsonSerializerOptions = default!;


    /// <summary>
    /// <inheritdoc cref="Parameters.IsOnline"/>
    /// </summary>
    [PersistentState] public bool? IsOnline { get; set; }
    //#if (multitenant == true)

    /// <summary>
    /// The profile the page was prerendered with, so the first interactive render already has the tenant's logo and color
    /// rather than the app's for a moment. Text, as a trimmed app reads no class from its state by reflection.
    /// </summary>
    [PersistentState] public string? PrerenderedTenantProfile { get; set; }
    //#endif

    private BitDir? currentDir;
    private bool? isIdentityPage;
    private UserDto? currentUser;
    private bool isCurrentUserLoadFailed;
    private Func<Task>? RetryCurrentUser => isCurrentUserLoadFailed ? ReloadCurrentUser : null;
    //#if (multitenant == true)
    private TenantDto? currentTenant;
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
    /// <summary>The tenant claim <see cref="TenantProfile"/> was loaded under: null for a visitor, whose tenant is the host's.</summary>
    private Guid? tenantProfileClaim;
    private bool isTenantProfileLoaded;
    //#endif
    private AppThemeType? currentTheme;
    private RouteData? currentRouteData;
    private List<Action> unsubscribers = [];
    private CancellationTokenSource getCurrentUserCts = new();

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
    /// Compares everything this layout renders or cascades with what it last rendered. Each render of the layout offers AppShell
    /// new parameters and cascades the user again to every component that takes it, so a render that would only repeat what
    /// is on screen is skipped.
    /// </summary>
    protected override bool ShouldRender()
    {
        object state = (Body, currentDir, currentUser, currentUserVersion, isCurrentUserLoadFailed, currentTheme, currentRouteData, IsOnline, isIdentityPage, partsDeferred
            //#if (multitenant == true)
            , currentTenant, TenantProfile
            //#endif
            );

        if (Equals(state, renderedState))
            return false;

        renderedState = state;
        return true;
    }


    protected override async Task OnInitializedAsync()
    {
        partsDeferred = RendererInfo.IsInteractive;
        //#if (multitenant == true)

        if (PrerenderedTenantProfile is not null)
        {
            TenantProfile = JsonSerializer.Deserialize(PrerenderedTenantProfile, jsonSerializerOptions.GetTypeInfo<TenantProfileDto>());
        }
        //#endif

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
            }));

            unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.IS_ONLINE_CHANGED, async payload =>
            {
                if (IsOnline == (bool?)payload)
                    return;
                var wasOffline = IsOnline is false;
                telemetryContext.IsOnline = IsOnline = (bool?)payload;
                await InvokeAsync(StateHasChanged);

                // Back online: what couldn't load while offline, such as the signed-in user's profile, loads now rather than on
                // the next reload. Only what's missing loads, and a load on its way isn't cancelled.
                if (wasOffline && IsOnline is true)
                {
                    await InvokeAsync(async () =>
                    {
                        var authUser = (await authManager.GetAuthenticationStateAsync()).User;
                        //#if (multitenant == true)
                        await LoadTenantProfile(authUser.GetTenantId(), getCurrentUserCts.Token);
                        StateHasChanged();
                        //#endif
                        if (authUser.IsAuthenticated() is false) return;
                        await Task.WhenAll(
                        [
                            LoadCurrentUser(authUser, getCurrentUserCts.Token),
                            //#if (multitenant == true)
                            SetCurrentTenantIfNeeded(authUser.GetTenantId(), getCurrentUserCts.Token),
                            //#endif
                        ]);
                        StateHasChanged();
                    });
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

            //#if (multitenant == true)
            unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.TENANT_UPDATED, _ => InvokeAsync(async () =>
            {
                // An address of its own, so no cache answers with the profile from before the change.
                TenantProfile = await tenantController.WithQuery("updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).GetProfile(getCurrentUserCts.Token);
                currentTenant = await tenantController.GetCurrentTenant(getCurrentUserCts.Token);
                StateHasChanged();
            })));

            //#endif
            await Task.WhenAll(SetCurrentUser(AuthenticationStateTask), SetCurrentThemeAndRootCssClasses());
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

    private ClaimsPrincipal? lastAuthUser;
    private async Task SetCurrentUser(Task<AuthenticationState> task)
    {
        var authUser = (await task).User;

        using var currentCts = getCurrentUserCts;
        getCurrentUserCts = new();
        await currentCts.TryCancel();

        if (authUser.IsAuthenticated() is false)
        {
            currentUser = null;
            isCurrentUserLoadFailed = false;
            //#if (multitenant == true)
            currentTenant = null;
            await LoadTenantProfile(tenantId: null, getCurrentUserCts.Token);
            //#endif
        }
        else
        {
            if (currentUser?.Id != authUser.GetUserId())
            {
                // The last account's name would stay if the new one's details couldn't load.
                currentUser = null;
                //#if (multitenant == true)
                currentTenant = null;
                //#endif
            }

            Task[] loads =
            [
                LoadCurrentUser(authUser, getCurrentUserCts.Token),
                //#if (multitenant == true)
                SetCurrentTenantIfNeeded(authUser.GetTenantId(), getCurrentUserCts.Token),
                LoadTenantProfile(authUser.GetTenantId(), getCurrentUserCts.Token),
                //#endif
            ];

            await Task.WhenAll(loads);
        }

        lastAuthUser = authUser;
    }

    private async Task ReloadCurrentUser()
    {
        await LoadCurrentUser((await authManager.GetAuthenticationStateAsync()).User, getCurrentUserCts.Token);
        StateHasChanged();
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

    //#if (multitenant == true)
    /// <summary>
    /// Resolves the tenant the user is currently signed into (shown next to the app version in AppShell).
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
    /// Loads what the tenant shows its visitors and users, again whenever signing in or out or switching tenants changes which
    /// tenant that is. Without it the app keeps its own brand and the features a tenant may turn off stay hidden (See
    /// FeatureView), so a failure isn't shown.
    /// </summary>
    private async Task LoadTenantProfile(Guid? tenantId, CancellationToken cancellationToken)
    {
        if (isTenantProfileLoaded && tenantProfileClaim == tenantId) return;

        using var loadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            if (RendererInfo.IsInteractive is false)
            {
                loadCts.CancelAfter(tenantProfilePrerenderTimeout);
            }

            // A tenant's users see what its visitors do, so the profile a visitor's cached page came with is theirs too.
            if (tenantId is null || TenantProfile?.Id != tenantId)
            {
                TenantProfile = await tenantController.GetProfile(loadCts.Token);
            }

            tenantProfileClaim = tenantId;
            isTenantProfileLoaded = true;

            if (RendererInfo.IsInteractive is false)
            {
                PrerenderedTenantProfile = JsonSerializer.Serialize(TenantProfile, jsonSerializerOptions.GetTypeInfo<TenantProfileDto>());
            }
        }
        catch (Exception exp) when (cancellationToken.IsCancellationRequested is false)
        {
            // The handler ignores a cancellation, and the caches would keep the page without the tenant's brand for days.
            exceptionHandler.Handle(loadCts.IsCancellationRequested ? new TransientException(localizer[nameof(AppStrings.TransientException)]) : exp, ExceptionDisplayKind.None);
        }
    }
    //#endif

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
            pubSubService.Publish(ClientAppMessages.CLOSE_NAV_PANEL);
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
