//+:cnd:noEmit
using Microsoft.AspNetCore.Components.Web;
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

    /// <summary>The tab it opens on, by the tab's key.</summary>
    [SupplyParameterFromQuery(Name = "tab")] private string? TabInUrl { get; set; }

    private string? openedIdInUrl;
    private Guid? currentUserId;
    private UserDto? selectedUser;
    private int? onlineUsersCount;
    private bool isIdCopied;
    private bool isLoadingSessions;
    private bool sessionsLoadFailed;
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
    private BitButton? backButton;
    private BitVirtualize<UserDto> usersList = default!;
    private readonly Dictionary<Guid, (int Index, UserDto User)> rows = [];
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
    private bool claimsLoadFailed;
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

        currentUserId = user.GetUserId();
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
        canExportPersonalData = user.HasFeature(AppFeatures.System.PersonalData_Export)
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
            var user = await FindUser(id);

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

    //#if (multitenant == true)
    /// <summary>With Users_Manage_Global the list holds people of other tenants too, who can be given nothing in this one.</summary>
    private string UserNotInTenantText => Localizer[nameof(AppStrings.UserNotInTenant), selectedUser?.DisplayName ?? "", CurrentTenant?.DisplayName ?? ""];

    //#endif
    private async Task LoadQuotaDefaults()
    {
        if (canSetQuotas is false || quotaDefaults.Count > 0) return;

        try
        {
            quotaDefaults = await roleManagementController.GetQuotaDefaults(CurrentCancellationToken);
        }
        catch (Exception exp) when (exp is not OperationCanceledException) // The fields then only miss the hint of the default.
        {
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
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

            for (var i = 0; i < page.Items.Length; i++)
            {
                if (page.Items[i].Id == selectedUser?.Id)
                {
                    // The row and the details show the same user, so a change made on one side shows on the other.
                    page.Items[i].Patch(selectedUser);
                    page.Items[i] = selectedUser;
                }

                rows[page.Items[i].Id] = (request.StartIndex + i, page.Items[i]);
            }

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
        ["onclick"] = EventCallback.Factory.Create(this, WrapHandled(() => OpenUser(user))),
        ["onkeydown"] = EventCallback.Factory.Create(this, WrapHandled(async (KeyboardEventArgs e) => { if (e.Key is "Enter") await OpenUser(user); }))
    };

    private async Task RefreshData()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await SelectUser(null);

        await Task.WhenAll(usersList.RefreshDataAsync(), LoadOnlineUsersCount(), LoadQuotaDefaults());
    }

    private async Task LoadOnlineUsersCount()
    {
        try
        {
            onlineUsersCount = await userManagementController.GetOnlineUsersCount(CurrentCancellationToken);
        }
        catch (Exception exp) when (exp is not OperationCanceledException) // The list is there without it.
        {
            onlineUsersCount = null;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private async Task<UserDto?> FindUser(Guid id)
    {
        var query = new ODataQuery { Filter = $"{nameof(UserDto.Id)} eq {id}", Top = 1 };

        return (await userManagementController.WithQuery(query.ToString()).GetUsers(CurrentCancellationToken)).Items.FirstOrDefault();
    }

    private async Task OpenUser(UserDto user)
    {
        if (user.Id == selectedUser?.Id) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await Task.WhenAll(SelectUser(user), FocusDetails());
    }

    /// <summary>On a phone the details take the place of the list, and the row that had the focus goes with it.</summary>
    private async Task FocusDetails()
    {
        StateHasChanged();
        await Task.Yield();

        await (backButton?.FocusAsync() ?? ValueTask.CompletedTask);
    }

    private async Task CloseUser()
    {
        if (selectedUser is not { } user) return;

        await SelectUser(null);

        StateHasChanged();
        await Task.Yield();

        if (rows.TryGetValue(user.Id, out var row))
        {
            await usersList.ActivateIndexAsync(row.Index);
        }
    }

    private async Task SelectUser(UserDto? user)
    {
        // A link, or a list read again meanwhile, brings another copy of the user than their row's.
        if (user is not null && rows.TryGetValue(user.Id, out var row) && ReferenceEquals(row.User, user) is false)
        {
            user.Patch(row.User);
            user = row.User;
        }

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

    private async Task RefreshSelectedUser()
    {
        if (selectedUser is not { } user) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        if (await FindUser(user.Id) is not { } current)
        {
            SnackBarService.Error(Localizer[nameof(AppStrings.UserNotFound)]);
            await RefreshData();
            return;
        }

        current.Patch(user);

        if (user.Id != selectedUser?.Id) return;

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
        claimsLoadFailed = false;
        userClaims = new();

        if (user is null || canManageRoles is false) return;

        var loadCts = loadUserClaimsCts = new();

        try
        {
            var claims = await userManagementController.GetClaims(user.Id, loadCts.Token);

            if (ReferenceEquals(loadUserClaimsCts, loadCts) is false) return;

            userClaims = claims;
            loadedClaimsUserId = user.Id;
        }
        catch (Exception exp) when (exp is not OperationCanceledException && ReferenceEquals(loadUserClaimsCts, loadCts))
        {
            claimsLoadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private async Task AddClaims(List<ClaimDto> claims)
    {
        if (selectedUser is not { } user) return;

        var changedClaims = userClaims; // Another user can be opened before the answer comes.

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.AddClaims(user.Id, claims, CurrentCancellationToken);

        changedClaims.Claims.AddRange(claims);
    }

    private async Task UpdateClaims(List<ClaimDto> claims)
    {
        if (selectedUser is not { } user) return;

        var changedClaims = userClaims;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.UpdateClaims(user.Id, claims, CurrentCancellationToken);

        changedClaims.Claims.RemoveAll(c => claims.Any(n => n.ClaimType == c.ClaimType));
        changedClaims.Claims.AddRange(claims);
    }

    private async Task DeleteClaims(List<ClaimDto> claims)
    {
        if (selectedUser is not { } user) return;

        var changedClaims = userClaims;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.DeleteClaims(user.Id, claims, CurrentCancellationToken);

        changedClaims.Claims.RemoveAll(c => claims.Any(d => d.ClaimType == c.ClaimType && d.ClaimValue == c.ClaimValue));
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

            sessionsLoadFailed = false;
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
        catch (Exception exp) when (exp is not OperationCanceledException && loadCts is not null && ReferenceEquals(loadUserSessionsCts, loadCts))
        {
            sessionsLoadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
        finally
        {
            if (loadCts is not null && ReferenceEquals(loadUserSessionsCts, loadCts))
            {
                isLoadingSessions = false;
            }
        }
    }

    private string DeleteUserMessage
    {
        get
        {
            var name = selectedUser?.DisplayName ?? "";

            //#if (multitenant == true)
            // Without Users_Manage_Global they leave this tenant only (See UserManagementController.Delete).
            if (canDisableAccounts is false)
                return Localizer[nameof(AppStrings.DeleteUserInTenantConfirmMessage), name];
            //#endif

            return Localizer[nameof(AppStrings.DeleteUserConfirmMessage), name];
        }
    }

    private async Task DeleteUser()
    {
        if (selectedUser is not { } user) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.Delete(user.Id, CurrentCancellationToken);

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

        await ReloadSessions(user);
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
        if (selectedUser is not { } user) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        using var response = await httpClient.GetAsync($"{IUserManagementController.ExportPersonalDataUri}/{user.Id}", CurrentCancellationToken);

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
        if (selectedUser is not { } user) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.RevokeUserSession(session.Id, CurrentCancellationToken);

        await ReloadSessions(user);
    }

    private Task ReloadSessions(UserDto user) => user.Id == selectedUser?.Id ? LoadSessions(user) : Task.CompletedTask;

    private void AskToRevokeApplication(UserSessionDto session) => (applicationToRevoke, isRevokeApplicationDialogOpen) = (session, true);

    private async Task RevokeApplication()
    {
        if (applicationToRevoke is null) return;

        await RevokeUserSession(applicationToRevoke);
    }

    private async Task RevokeAllSessions()
    {
        if (selectedUser is not { } user) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.RevokeAllUserSessions(user.Id, CurrentCancellationToken);

        await ReloadSessions(user);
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
