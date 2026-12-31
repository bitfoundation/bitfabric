//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Pages.Management;

public partial class RolesPage
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    //#if (multitenant == true)
    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }

    //#endif
    /// <summary>The open group, so a link, a reload and Back find it. Read as text, so a broken id opens the list instead of failing.</summary>
    [SupplyParameterFromQuery(Name = "id")] private string? IdInUrl { get; set; }

    private string? openedIdInUrl;
    private RoleDto? selectedRole;
    private Guid? loadedRoleId;
    private string? newRoleName;
    private string? editRoleName;
    private bool isDeleteDialogOpen;
    private bool isNewRoleDialogOpen;
    private bool isRenameDialogOpen;
    private bool isAddMembersDialogOpen;
    private bool canManageRoles;
    private bool canSetQuotas;
    private List<ClaimDto> quotaDefaults = [];
    private List<ClaimDto> selectedRoleClaims = [];
    private readonly SortedList<int, UserDto> addedUsers = new();
    private bool isRemoveRoleFromAllUsersDialogOpen;
    private CancellationTokenSource? loadRoleDataCts;
    private string? searchText;
    private long? rolesCount;
    private string? membersSearchText;
    private long? membersCount;
    private string? nonMembersSearchText;
    private long? nonMembersCount;
    private bool loadFailed;
    private bool membersLoadFailed;
    private bool nonMembersLoadFailed;
    private BitSearchBox searchBox = default!;
    private BitVirtualize<RoleDto> rolesList = default!;
    private BitVirtualize<UserDto>? membersList;
    private BitVirtualize<UserDto>? nonMembersList;
    private ButilSubscription[] searchShortcuts = [];


    [AutoInject] IRoleManagementController roleManagementController = default!;
    [AutoInject] Keyboard keyboard = default!;
    [AutoInject] SharedSettings sharedSettings = default!;


    private string RolesCountText
    {
        get
        {
            //#if (multitenant == true)
            if (CurrentTenant?.DisplayName is { } tenant)
                return rolesCount is 1 ? Localizer[nameof(AppStrings.OneUserGroupInTenant), tenant] : Localizer[nameof(AppStrings.UserGroupsCountInTenant), rolesCount!, tenant];

            //#endif
            return rolesCount is 1 ? Localizer[nameof(AppStrings.OneUserGroup)] : Localizer[nameof(AppStrings.UserGroupsCount), rolesCount!];
        }
    }

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        var user = (await AuthenticationStateTask).User;

        canManageRoles = user.HasFeature(AppFeatures.Management.Roles_Manage);
        canSetQuotas = canManageRoles && AppQuotas.SettableBy(user).Length > 0;

        if (canSetQuotas)
        {
            quotaDefaults = await roleManagementController.GetQuotaDefaults(CurrentCancellationToken);
        }
    }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (InPrerenderSession || IdInUrl == openedIdInUrl) return;

        var idInUrl = openedIdInUrl = IdInUrl;

        if (Guid.TryParse(IdInUrl, out var id) is false)
        {
            await SelectRole(null);
        }
        else if (id != selectedRole?.Id && await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken))
        {
            var query = new ODataQuery { Filter = $"{nameof(RoleDto.Id)} eq {id}", Top = 1 };
            var role = (await roleManagementController.WithQuery(query.ToString()).GetRoles(CurrentCancellationToken)).Items.FirstOrDefault();

            if (IdInUrl != idInUrl) return; // Another one was opened meanwhile.

            await SelectRole(role);
        }
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        searchShortcuts = [await keyboard.Subscribe(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Ctrl),
                           await keyboard.Subscribe(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Meta)];
    }

    private async ValueTask<BitVirtualizeItemsProviderResult<RoleDto>> LoadRoles(BitVirtualizeItemsProviderRequest request)
    {
        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
            {
                loadFailed = true;
                rolesCount = null;
                return new([], 0);
            }

            var query = new ODataQuery
            {
                Skip = request.StartIndex,
                Top = request.Count,
                OrderBy = $"{nameof(RoleDto.Name)} asc, {nameof(RoleDto.Id)} asc"
            };

            if (string.IsNullOrWhiteSpace(searchText) is false)
            {
                query.Filter = $"contains(tolower({nameof(RoleDto.Name)}),'{searchText.Trim().ToLowerInvariant().Replace("'", "''")}')";
            }

            var page = await roleManagementController.WithQuery(query.ToString()).GetRoles(request.CancellationToken);

            loadFailed = false;
            rolesCount = page.TotalCount;

            return new(page.Items, (int)page.TotalCount);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            rolesCount = null;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            return new([], 0);
        }
        finally
        {
            StateHasChanged();
        }
    }

    private IReadOnlyDictionary<string, object> RoleRowAttributes(RoleDto role) => new Dictionary<string, object>
    {
        ["aria-selected"] = role.Id == selectedRole?.Id ? "true" : "false",
        ["onfocus"] = EventCallback.Factory.Create(this, WrapHandled(() => SelectRole(role, fromRow: true)))
    };

    private async ValueTask<BitVirtualizeItemsProviderResult<UserDto>> LoadMembers(BitVirtualizeItemsProviderRequest request)
    {
        if (selectedRole is null) return new([], 0);

        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
            {
                membersLoadFailed = true;
                membersCount = null;
                return new([], 0);
            }

            var page = await roleManagementController.WithQuery(UserDto.ListQuery(membersSearchText, request.StartIndex, request.Count))
                                                     .GetMembers(selectedRole.Id, request.CancellationToken);

            membersLoadFailed = false;
            membersCount = page.TotalCount;

            return new(page.Items, (int)page.TotalCount);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            membersLoadFailed = true;
            membersCount = null;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            return new([], 0);
        }
        finally
        {
            StateHasChanged();
        }
    }

    private async ValueTask<BitVirtualizeItemsProviderResult<UserDto>> LoadNonMembers(BitVirtualizeItemsProviderRequest request)
    {
        if (selectedRole is null) return new([], 0);

        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
            {
                nonMembersLoadFailed = true;
                return new([], 0);
            }

            // The users added here keep their rows, which the server no longer returns.
            var end = request.StartIndex + request.Count;
            var addedBefore = addedUsers.Keys.Count(index => index < request.StartIndex);
            var addedWithin = addedUsers.Keys.Count(index => index >= request.StartIndex && index < end);

            var page = await roleManagementController.WithQuery(UserDto.ListQuery(nonMembersSearchText, request.StartIndex - addedBefore, request.Count - addedWithin))
                                                     .GetNonMembers(selectedRole.Id, request.CancellationToken);

            List<UserDto> rows = [];
            var next = 0;
            for (var index = request.StartIndex; index < end; index++)
            {
                if (addedUsers.TryGetValue(index, out var added)) rows.Add(added);
                else if (next < page.Items.Length) rows.Add(page.Items[next++]);
                else break;
            }

            nonMembersLoadFailed = false;
            nonMembersCount = page.TotalCount + addedUsers.Count;

            return new(rows, (int)nonMembersCount);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            nonMembersLoadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            return new([], 0);
        }
    }

    private async Task RefreshData()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await SelectRole(null);

        await rolesList.RefreshDataAsync();
    }

    private async Task SelectRole(RoleDto? role, bool fromRow = false)
    {
        // A row selects on focus, so getting the focus back would ask again.
        if (role is not null && await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken, restoreFocus: fromRow is false) is false) return;

        CancellationTokenSource? loadCts = null;

        if (loadRoleDataCts is not null)
        {
            using var currentCts = loadRoleDataCts;
            loadRoleDataCts = null;

            await currentCts.TryCancel();
        }

        var isSameRole = role is not null && role.Id == selectedRole?.Id;

        if (isSameRole is false)
        {
            membersSearchText = null;
            membersCount = null;
        }

        // Only opening one from the list is a step for Back to undo, not going from one to the next.
        var isStep = role is not null && selectedRole is null;

        selectedRole = role;
        loadedRoleId = null;
        selectedRoleClaims = [];

        if (role?.Id.ToString() != IdInUrl)
        {
            NavigationManager.NavigateTo(NavigationManager.GetUriWithQueryParameter("id", role?.Id), replace: isStep is false);
        }

        if (role is null || canManageRoles is false) return;

        loadCts = loadRoleDataCts = new();

        if (isSameRole && membersList is not null)
        {
            await membersList.RefreshDataAsync();
        }

        var roleClaims = await roleManagementController.GetClaims(role.Id, loadCts.Token);

        if (ReferenceEquals(loadRoleDataCts, loadCts) is false) return;

        selectedRoleClaims = roleClaims;

        loadedRoleId = role.Id;
    }

    private bool IsSelectedRoleLoaded => loadedRoleId is not null && loadedRoleId == selectedRole?.Id;

    private async Task AddRole()
    {
        if (string.IsNullOrWhiteSpace(newRoleName)) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var role = await roleManagementController.Create(new RoleDto { Name = newRoleName.Trim() }, CurrentCancellationToken);

        newRoleName = null;

        await rolesList.RefreshDataAsync();
        await SelectRole(role);
    }

    private async Task EditRole()
    {
        if (string.IsNullOrWhiteSpace(editRoleName) || selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var role = await roleManagementController.Update(new RoleDto { Id = selectedRole.Id, Name = editRoleName.Trim() }, CurrentCancellationToken);

        selectedRole.Name = role.Name;

        await rolesList.RefreshDataAsync();
    }

    private async Task DeleteRole()
    {
        if (selectedRole is null) return;
        if (AppRoles.IsBuiltInRole(selectedRole.Name)) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.Delete(selectedRole.Id, CurrentCancellationToken);

        await RefreshData();
    }

    private static bool IsAdminRole(string? roleName)
    {
        return roleName is AppRoles.GlobalAdmin
            //#if (multitenant == true)
            or AppRoles.TenantAdmin
            //#endif
            ;
    }

    /// <summary>An admin group holds its features by its name rather than as claims, and they can't be changed.</summary>
    private static List<ClaimDto> AdminRoleFeatures(string? roleName)
    {
        return [.. AppFeatures.GetRoleImpliedFeatures(name => name == roleName)
                              .Select(f => new ClaimDto { ClaimType = AppClaimTypes.FEATURES, ClaimValue = f.Value })];
    }

    /// <summary>An admin group holds its quotas by its name too, each at its highest.</summary>
    private List<ClaimDto> AdminRoleQuotas(string? roleName)
    {
        return [.. AppQuotas.GetRoleImpliedQuotas(name => name == roleName, sharedSettings)
                            .Select(q => new ClaimDto { ClaimType = q.Quota.ClaimType, ClaimValue = q.Value.ToString(CultureInfo.InvariantCulture) })];
    }

    private async Task AddClaims(List<ClaimDto> claims)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.AddClaims(selectedRole.Id, claims, CurrentCancellationToken);

        selectedRoleClaims.AddRange(claims);
    }

    private async Task UpdateClaims(List<ClaimDto> claims)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.UpdateClaims(selectedRole.Id, claims, CurrentCancellationToken);

        selectedRoleClaims.RemoveAll(c => claims.Any(n => n.ClaimType == c.ClaimType));
        selectedRoleClaims.AddRange(claims);
    }

    private async Task DeleteClaims(List<ClaimDto> claims)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.DeleteClaims(selectedRole.Id, claims, CurrentCancellationToken);

        selectedRoleClaims.RemoveAll(c => claims.Any(d => d.ClaimType == c.ClaimType && d.ClaimValue == c.ClaimValue));
    }

    private async Task AddMember(UserDto user, int index)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.SetUserRole(new() { UserId = user.Id, RoleId = selectedRole.Id, IsInRole = true }, CurrentCancellationToken);

        addedUsers[index] = user;
    }

    private async Task CloseAddMembers()
    {
        addedUsers.Clear();
        nonMembersSearchText = null;

        await (membersList?.RefreshDataAsync() ?? Task.CompletedTask);
    }

    private async Task RemoveMember(UserDto user)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.SetUserRole(new() { UserId = user.Id, RoleId = selectedRole.Id, IsInRole = false }, CurrentCancellationToken);

        await (membersList?.RefreshDataAsync() ?? Task.CompletedTask);
    }

    //#if (notification == true || signalR == true)
    private string? notificationMessage;
    private string? notificationPageUrl;
    private async Task SendNotification()
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.SendNotification(new()
        {
            RoleId = selectedRole.Id,
            Message = notificationMessage,
            PageUrl = string.IsNullOrWhiteSpace(notificationPageUrl) ? null : notificationPageUrl
        }, CurrentCancellationToken);

        notificationMessage = null;
        notificationPageUrl = null;
    }
    //#endif

    private async Task RemoveAllUsersFromRole()
    {
        if (selectedRole is null) return;

        if (selectedRole.Name == AppRoles.GlobalAdmin)
        {
            SnackBarService.Error(Localizer[nameof(AppStrings.UserCantUnassignAllGlobalAdminsErrorMessage)]);
            return;
        }

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.RemoveAllUsersFromRole(selectedRole.Id, CurrentCancellationToken);

        await (membersList?.RefreshDataAsync() ?? Task.CompletedTask);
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

        if (loadRoleDataCts is not null)
        {
            await loadRoleDataCts.TryCancel();
            loadRoleDataCts.Dispose();
        }

        await base.DisposeAsync(disposing);
    }
}
