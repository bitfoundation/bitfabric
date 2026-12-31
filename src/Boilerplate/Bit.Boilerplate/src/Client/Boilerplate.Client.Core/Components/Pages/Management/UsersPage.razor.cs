//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif
namespace Boilerplate.Client.Core.Components.Pages.Management;

public partial class UsersPage
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    //#if (multitenant == true)
    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }

    //#endif
    /// <summary>The open user, so a link, a reload and Back find them. Read as text, so a broken id opens the list instead of failing.</summary>
    [SupplyParameterFromQuery(Name = "id")] private string? IdInUrl { get; set; }

    private string? openedIdInUrl;
    private UserDto? selectedUser;
    private int? onlineUsersCount;
    private bool isIdCopied;
    private bool isLoadingSessions;
    private string? sessionSearchText;
    private bool isDeleteUserDialogOpen;
    private bool isDisableUserDialogOpen;
    private bool isRevokeAllUserSessionsDialogOpen;
    private CancellationTokenSource? loadUserSessionsCts;
    private List<UserSessionDto> allUserSessions = [];
    private List<UserSessionDto> filteredDeviceSessions = [];
    private List<UserSessionDto> filteredApplicationSessions = [];
    private UserSessionDto? applicationToRevoke;
    private bool isRevokeApplicationDialogOpen;
    private string? searchText;
    private bool loadFailed;
    private long? usersCount;
    private BitSearchBox searchBox = default!;
    private BitVirtualize<UserDto> usersList = default!;
    private ButilSubscription[] searchShortcuts = [];
    private bool canManageUsers;
    //#if (multitenant == true)
    /// <summary>With Users_Manage_Global the list holds every tenant's users, while a user's features are still the current tenant's.</summary>
    private bool showsAllTenants;
    private bool canInvite;
    private bool isInviteModalOpen;
    private string InviteTitle => CurrentTenant is null ? Localizer[nameof(AppStrings.Invite)] : Localizer[nameof(AppStrings.InviteUserToTenant), CurrentTenant.DisplayName!];
    //#endif
    private bool canDisableAccounts;
    private bool canManageRoles;
    private bool canSetQuotas;
    private bool canExportPersonalData;
    private List<ClaimDto> quotaDefaults = [];
    private UserClaimsDto userClaims = new();
    private Guid? loadedClaimsUserId;
    private CancellationTokenSource? loadUserClaimsCts;


    [AutoInject] HttpClient httpClient = default!;
    [AutoInject] Clipboard clipboard = default!;
    [AutoInject] FileSaveService fileSaveService = default!;
    [AutoInject] IUserManagementController userManagementController = default!;
    [AutoInject] Keyboard keyboard = default!;
    [AutoInject] IRoleManagementController roleManagementController = default!;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        var user = (await AuthenticationStateTask).User;

        canManageUsers = user.HasFeature(AppFeatures.Management.Users_Manage);
        //#if (multitenant == true)
        showsAllTenants = user.HasFeature(AppFeatures.Management.Users_Manage_Global);
        canInvite = await AuthorizationService.IsAuthorized(user, AppFeatures.Management.Tenant_Invite);
        //#endif
        // Under multitenancy, without Users_Manage_Global one disables a user in the current tenant only (See UserManagementController.Disable).
        canDisableAccounts = canManageUsers
            //#if (multitenant == true)
            && user.HasFeature(AppFeatures.Management.Users_Manage_Global)
            //#endif
            ;
        canManageRoles = user.HasFeature(AppFeatures.Management.Roles_Manage);
        canSetQuotas = canManageRoles && AppQuotas.SettableBy(user).Length > 0;
        // Under multitenancy an export spans every tenant of the account, so only Users_Manage_Global may take one.
        canExportPersonalData = user.HasFeature(AppFeatures.Management.PersonalData_Export)
            //#if (multitenant == true)
            && user.HasFeature(AppFeatures.Management.Users_Manage_Global)
            //#endif
            ;

        await Task.WhenAll(LoadOnlineUsersCount(), LoadQuotaDefaults());
    }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (InPrerenderSession || IdInUrl == openedIdInUrl) return;

        var idInUrl = openedIdInUrl = IdInUrl;

        if (Guid.TryParse(IdInUrl, out var id) is false)
        {
            await SelectUser(null);
        }
        else if (id != selectedUser?.Id && await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken))
        {
            var query = new ODataQuery { Filter = $"{nameof(UserDto.Id)} eq {id}", Top = 1 };
            var user = (await userManagementController.WithQuery(query.ToString()).GetUsers(CurrentCancellationToken)).Items.FirstOrDefault();

            if (IdInUrl != idInUrl) return; // Another one was opened meanwhile.

            if (user is null)
            {
                SnackBarService.Error(Localizer[nameof(AppStrings.UserNotFound)]);
            }

            await SelectUser(user);
        }
    }

    private string UsersCountText
    {
        get
        {
            //#if (multitenant == true)
            if (showsAllTenants)
                return usersCount is 1 ? Localizer[nameof(AppStrings.OneUserInAllTenants)] : Localizer[nameof(AppStrings.UsersCountInAllTenants), usersCount!];

            if (CurrentTenant?.DisplayName is { } tenant)
                return usersCount is 1 ? Localizer[nameof(AppStrings.OneUserInTenant), tenant] : Localizer[nameof(AppStrings.UsersCountInTenant), usersCount!, tenant];

            //#endif
            return usersCount is 1 ? Localizer[nameof(AppStrings.OneUser)] : Localizer[nameof(AppStrings.UsersCount), usersCount!];
        }
    }

    private string InCurrentTenant(string hint)
    {
        //#if (multitenant == true)
        if (showsAllTenants && CurrentTenant?.DisplayName is { } tenant)
            return $"{Localizer[nameof(AppStrings.InTenant), tenant]} {hint}";

        //#endif
        return hint;
    }

    private async Task LoadQuotaDefaults()
    {
        if (canSetQuotas is false) return;

        quotaDefaults = await roleManagementController.GetQuotaDefaults(CurrentCancellationToken);
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        searchShortcuts = [await keyboard.Subscribe(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Ctrl),
                           await keyboard.Subscribe(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Meta)];
    }

    private async ValueTask<BitVirtualizeItemsProviderResult<UserDto>> LoadUsers(BitVirtualizeItemsProviderRequest request)
    {
        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
            {
                loadFailed = true;
                usersCount = null;
                return new([], 0);
            }

            var query = UserDto.ListQuery(searchText, request.StartIndex, request.Count);
            var page = await userManagementController.WithQuery(query).GetUsers(request.CancellationToken);

            loadFailed = false;
            usersCount = page.TotalCount;

            return new(page.Items, (int)page.TotalCount);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            usersCount = null;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            return new([], 0);
        }
        finally
        {
            StateHasChanged();
        }
    }

    private IReadOnlyDictionary<string, object> UserRowAttributes(UserDto user) => new Dictionary<string, object>
    {
        ["aria-selected"] = user.Id == selectedUser?.Id ? "true" : "false",
        ["onfocus"] = EventCallback.Factory.Create(this, WrapHandled(() => SelectUser(user)))
    };

    private async Task RefreshData()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await SelectUser(null);

        await Task.WhenAll(usersList.RefreshDataAsync(), LoadOnlineUsersCount());
    }

    private async Task LoadOnlineUsersCount()
    {
        onlineUsersCount = await userManagementController.GetOnlineUsersCount(CurrentCancellationToken);
    }

    private async Task SelectUser(UserDto? user)
    {
        if (user is not null && user.Id == selectedUser?.Id) return;

        // A row selects on focus, so getting the focus back would ask again.
        if (user is not null && await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken, restoreFocus: false) is false) return;

        // Only opening one from the list is a step for Back to undo, not going from one to the next.
        var isStep = user is not null && selectedUser is null;

        selectedUser = user;
        isIdCopied = false;
        sessionSearchText = null;

        if (user?.Id.ToString() != IdInUrl)
        {
            NavigationManager.NavigateTo(NavigationManager.GetUriWithQueryParameter("id", user?.Id), replace: isStep is false);
        }

        await Task.WhenAll(LoadSessions(user), LoadClaims(user));
    }

    private bool IsSelectedUserClaimsLoaded => loadedClaimsUserId is not null && loadedClaimsUserId == selectedUser?.Id;

    private async Task LoadClaims(UserDto? user)
    {
        if (loadUserClaimsCts is not null)
        {
            using var previousCts = loadUserClaimsCts;
            loadUserClaimsCts = null;
            await previousCts.TryCancel();
        }

        loadedClaimsUserId = null;
        userClaims = new();

        if (user is null || canManageRoles is false) return;

        var loadCts = loadUserClaimsCts = new();

        var claims = await userManagementController.GetClaims(user.Id, loadCts.Token);

        if (ReferenceEquals(loadUserClaimsCts, loadCts) is false) return;

        userClaims = claims;
        loadedClaimsUserId = user.Id;
    }

    private async Task AddClaims(List<ClaimDto> claims)
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.AddClaims(selectedUser.Id, claims, CurrentCancellationToken);

        userClaims.Claims.AddRange(claims);
    }

    private async Task UpdateClaims(List<ClaimDto> claims)
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.UpdateClaims(selectedUser.Id, claims, CurrentCancellationToken);

        userClaims.Claims.RemoveAll(c => claims.Any(n => n.ClaimType == c.ClaimType));
        userClaims.Claims.AddRange(claims);
    }

    private async Task DeleteClaims(List<ClaimDto> claims)
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.DeleteClaims(selectedUser.Id, claims, CurrentCancellationToken);

        userClaims.Claims.RemoveAll(c => claims.Any(d => d.ClaimType == c.ClaimType && d.ClaimValue == c.ClaimValue));
    }

    private async Task LoadSessions(UserDto? user)
    {
        CancellationTokenSource? loadCts = null;

        try
        {
            if (loadUserSessionsCts is not null)
            {
                using var previousCts = loadUserSessionsCts;
                loadUserSessionsCts = null;
                await previousCts.TryCancel();
            }

            allUserSessions = [];
            filteredDeviceSessions = [];
            filteredApplicationSessions = [];

            if (user is null) return;

            loadCts = loadUserSessionsCts = new();
            isLoadingSessions = true;

            var userSessions = await userManagementController.GetUserSessions(user.Id, loadCts.Token);

            if (ReferenceEquals(loadUserSessionsCts, loadCts) is false) return;

            allUserSessions = userSessions;

            SearchSessions();
        }
        finally
        {
            if (loadCts is not null && ReferenceEquals(loadUserSessionsCts, loadCts))
            {
                isLoadingSessions = false;
            }
        }
    }

    private async Task DeleteUser()
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.Delete(selectedUser.Id, CurrentCancellationToken);

        await RefreshData();
    }

    private static bool IsDisabled(UserDto user) => user.DisabledOn is not null
        //#if (multitenant == true)
        || user.DisabledInTenantOn is not null
        //#endif
        ;

    private bool CanDisable(UserDto user) => canDisableAccounts ? user.DisabledOn is null : canManageUsers
        //#if (multitenant == true)
        && user.DisabledInTenantOn is null
        //#endif
        ;

    private bool CanEnable(UserDto user) => (canDisableAccounts && user.DisabledOn is not null)
        //#if (multitenant == true)
        || (canManageUsers && user.DisabledInTenantOn is not null)
        //#endif
        ;

    private string DisableUserMessage
    {
        get
        {
            var name = selectedUser?.DisplayName ?? "";

            //#if (multitenant == true)
            if (canDisableAccounts is false)
                return Localizer[nameof(AppStrings.DisableUserInTenantConfirmMessage), name];
            //#endif

            return Localizer[nameof(AppStrings.DisableUserConfirmMessage), name];
        }
    }

    private async Task DisableUser()
    {
        if (selectedUser is not { } user) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.Disable(user.Id, CurrentCancellationToken);

        user.LastSeenOn = null; // Their sessions ended.

        if (canDisableAccounts)
        {
            user.DisabledOn = TimeProvider.GetUtcNow();
        }
        //#if (multitenant == true)
        else
        {
            user.DisabledInTenantOn = TimeProvider.GetUtcNow();
        }
        //#endif

        await LoadSessions(user);
    }

    private async Task EnableUser()
    {
        if (selectedUser is not { } user) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.Enable(user.Id, CurrentCancellationToken);

        if (canDisableAccounts && user.DisabledOn is not null)
        {
            user.DisabledOn = null;
        }
        //#if (multitenant == true)
        else
        {
            user.DisabledInTenantOn = null;
        }
        //#endif
    }

    /// <summary>
    /// The same zip the user can download for themselves (See <c>PrivacySection</c>), for a request that arrived by
    /// e-mail, through a representative, or from somebody who can no longer sign in.
    /// </summary>
    private async Task ExportUserPersonalData()
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        using var response = await httpClient.GetAsync($"{IUserManagementController.ExportPersonalDataUri}/{selectedUser.Id}", CurrentCancellationToken);

        var fileName = response.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? "personal-data.zip";
        var content = await response.Content.ReadAsByteArrayAsync(CurrentCancellationToken);

        await fileSaveService.Save(fileName, "application/zip", content);
    }

    private async Task CopyUserId()
    {
        if (selectedUser is null) return;

        await clipboard.WriteText(selectedUser.Id.ToString());

        isIdCopied = true;
    }

    private string GenderText(Gender? gender) => gender switch
    {
        Gender.Male => Localizer[nameof(AppStrings.GenderMale)],
        Gender.Female => Localizer[nameof(AppStrings.GenderFemale)],
        Gender.Other => Localizer[nameof(AppStrings.GenderOther)],
        _ => "—"
    };

    private async Task RevokeUserSession(UserSessionDto session)
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.RevokeUserSession(session.Id, CurrentCancellationToken);

        await LoadSessions(selectedUser);
    }

    private void AskToRevokeApplication(UserSessionDto session) => (applicationToRevoke, isRevokeApplicationDialogOpen) = (session, true);

    private async Task RevokeApplication()
    {
        if (applicationToRevoke is null) return;

        await RevokeUserSession(applicationToRevoke);
    }

    private async Task RevokeAllSessions()
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.RevokeAllUserSessions(selectedUser.Id, CurrentCancellationToken);

        await LoadSessions(selectedUser);
    }

    private void SearchSessions()
    {
        var filteredUserSessions = allUserSessions;

        if (string.IsNullOrWhiteSpace(sessionSearchText) is false)
        {
            var t = sessionSearchText.Trim();
            filteredUserSessions = [.. allUserSessions.Where(us => string.Join('|', us.IP, us.Address, us.DeviceInfo, us.OAuthClientName, us.OAuthClientId, TimeZoneService.ToLocalTime(us.RenewedOnDateTimeOffset), us.Id).Contains(t, StringComparison.InvariantCultureIgnoreCase))];
        }

        filteredDeviceSessions = [.. filteredUserSessions.Where(us => us.IsAuthorizedApplication is false)];
        filteredApplicationSessions = [.. filteredUserSessions.Where(us => us.IsAuthorizedApplication)];
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        try
        {
            foreach (var shortcut in searchShortcuts)
            {
                await shortcut.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }

        if (loadUserSessionsCts is not null)
        {
            await loadUserSessionsCts.TryCancel();
            loadUserSessionsCts.Dispose();
        }

        if (loadUserClaimsCts is not null)
        {
            await loadUserClaimsCts.TryCancel();
            loadUserClaimsCts.Dispose();
        }

        await base.DisposeAsync(disposing);
    }
}
