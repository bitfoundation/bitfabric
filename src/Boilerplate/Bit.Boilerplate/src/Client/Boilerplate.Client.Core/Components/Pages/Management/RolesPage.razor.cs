//+:cnd:noEmit
using Microsoft.AspNetCore.Components.Web;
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

    /// <summary>The tab it opens on, by the tab's key.</summary>
    [SupplyParameterFromQuery(Name = "tab")] private string? TabInUrl { get; set; }

    private string? openedIdInUrl;
    private RoleDto? selectedRole;
    private Guid? loadedRoleId;
    private string? newRoleName;
    private string? editRoleName;
    private string? roleNameError;
    private bool isRoleSaved;
    private bool isDeleteDialogOpen;
    private bool isNewRoleDialogOpen;
    private bool isRenameDialogOpen;
    private bool isAddMembersDialogOpen;
    private bool canManageRoles;
    private bool canSetQuotas;
    private List<ClaimDto> quotaDefaults = [];
    private List<ClaimDto> selectedRoleClaims = [];
    private bool claimsLoadFailed;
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
    private BitButton? backButton;
    private BitVirtualize<RoleDto> rolesList = default!;
    private readonly Dictionary<Guid, int> rowIndexes = [];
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

        await LoadQuotaDefaults();
    }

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

            for (var i = 0; i < page.Items.Length; i++)
            {
                rowIndexes[page.Items[i].Id] = request.StartIndex + i;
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
        ["onclick"] = EventCallback.Factory.Create(this, WrapHandled(() => OpenRole(role))),
        ["onkeydown"] = EventCallback.Factory.Create(this, WrapHandled(async (KeyboardEventArgs e) => { if (e.Key is "Enter") await OpenRole(role); }))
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

        await Task.WhenAll(rolesList.RefreshDataAsync(), LoadQuotaDefaults());
    }

    private async Task OpenRole(RoleDto role)
    {
        if (role.Id == selectedRole?.Id) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await Task.WhenAll(SelectRole(role), FocusDetails());
    }

    /// <summary>On a phone the details take the place of the list, and the row that had the focus goes with it.</summary>
    private async Task FocusDetails()
    {
        StateHasChanged();
        await Task.Yield();

        await (backButton?.FocusAsync() ?? ValueTask.CompletedTask);
    }

    private async Task CloseRole()
    {
        if (selectedRole is not { } role) return;

        await SelectRole(null);

        StateHasChanged();
        await Task.Yield();

        if (rowIndexes.TryGetValue(role.Id, out var index))
        {
            await rolesList.ActivateIndexAsync(index);
        }
    }

    private async Task RefreshSelectedRole()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await SelectRole(selectedRole);
    }

    private async Task SelectRole(RoleDto? role)
    {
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
            //#if (notification == true || signalR == true)
            notificationMessage = null;
            notificationPageUrl = null;
            //#endif
        }

        // Only opening one from the list is a step for Back to undo, not going from one to the next.
        var isStep = role is not null && selectedRole is null;

        selectedRole = role;
        loadedRoleId = null;
        claimsLoadFailed = false;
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

        try
        {
            var roleClaims = await roleManagementController.GetClaims(role.Id, loadCts.Token);

            if (ReferenceEquals(loadRoleDataCts, loadCts) is false) return;

            selectedRoleClaims = roleClaims;
            loadedRoleId = role.Id;
        }
        catch (Exception exp) when (exp is not OperationCanceledException && ReferenceEquals(loadRoleDataCts, loadCts))
        {
            claimsLoadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private bool IsSelectedRoleLoaded => loadedRoleId is not null && loadedRoleId == selectedRole?.Id;

    private async Task AddRole()
    {
        isRoleSaved = false;

        if (string.IsNullOrWhiteSpace(newRoleName)) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        if (await SaveRole(() => roleManagementController.Create(new RoleDto { Name = newRoleName.Trim() }, CurrentCancellationToken)) is not { } role) return;

        newRoleName = null;

        await rolesList.RefreshDataAsync();
        await SelectRole(role);
    }

    private async Task EditRole()
    {
        isRoleSaved = false;

        if (string.IsNullOrWhiteSpace(editRoleName) || selectedRole is not { } role) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        if (await SaveRole(() => roleManagementController.Update(new RoleDto { Id = role.Id, Name = editRoleName.Trim() }, CurrentCancellationToken)) is not { } saved) return;

        role.Name = saved.Name;

        await rolesList.RefreshDataAsync();
    }

    /// <summary>Says under the name what is wrong with it, such as that it is taken, and returns null.</summary>
    private async Task<RoleDto?> SaveRole(Func<Task<RoleDto>> save)
    {
        roleNameError = null;

        try
        {
            var role = await save();
            isRoleSaved = true;
            return role;
        }
        catch (ResourceValidationException exp)
        {
            roleNameError = string.Join(" ", exp.Payload.Details.SelectMany(d => d.Errors).Select(e => e.Message));
            return null;
        }
        catch (BadRequestException exp)
        {
            roleNameError = exp.Message; // A built-in group's name.
            return null;
        }
    }

    /// <summary>A dialog whose name wasn't saved stays open with it.</summary>
    private void KeepUnsavedName(BitDialogDismissArgs args) => args.Cancel = args.Reason is BitDialogDismissReason.OkButton && isRoleSaved is false;

    private async Task DeleteRole()
    {
        if (selectedRole is not { } role) return;
        if (AppRoles.IsBuiltInRole(role.Name)) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.Delete(role.Id, CurrentCancellationToken);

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

    /// <summary>Whom a group the app makes is for.</summary>
    private string? RoleHint(string? roleName)
    {
        return roleName switch
        {
            AppRoles.Members => Localizer[nameof(AppStrings.MembersUserGroupHint)].Value,
            AppRoles.GlobalAdmin => Localizer[nameof(AppStrings.GlobalAdminUserGroupHint)].Value,
            //#if (multitenant == true)
            AppRoles.TenantAdmin => Localizer[nameof(AppStrings.TenantAdminUserGroupHint)].Value,
            //#endif
            _ => null
        };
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
        if (selectedRole is not { } role) return;

        var changedClaims = selectedRoleClaims; // Another group can be opened before the answer comes.

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.AddClaims(role.Id, claims, CurrentCancellationToken);

        changedClaims.AddRange(claims);
    }

    private async Task UpdateClaims(List<ClaimDto> claims)
    {
        if (selectedRole is not { } role) return;

        var changedClaims = selectedRoleClaims;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.UpdateClaims(role.Id, claims, CurrentCancellationToken);

        changedClaims.RemoveAll(c => claims.Any(n => n.ClaimType == c.ClaimType));
        changedClaims.AddRange(claims);
    }

    private async Task DeleteClaims(List<ClaimDto> claims)
    {
        if (selectedRole is not { } role) return;

        var changedClaims = selectedRoleClaims;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.DeleteClaims(role.Id, claims, CurrentCancellationToken);

        changedClaims.RemoveAll(c => claims.Any(d => d.ClaimType == c.ClaimType && d.ClaimValue == c.ClaimValue));
    }

    private async Task AddMember(UserDto user, int index)
    {
        if (selectedRole is not { } role) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.SetUserRole(new() { UserId = user.Id, RoleId = role.Id, IsInRole = true }, CurrentCancellationToken);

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
        if (selectedRole is not { } role) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.SetUserRole(new() { UserId = user.Id, RoleId = role.Id, IsInRole = false }, CurrentCancellationToken);

        await (membersList?.RefreshDataAsync() ?? Task.CompletedTask);
    }

    //#if (notification == true || signalR == true)
    private string? notificationMessage;
    private string? notificationPageUrl;
    private async Task SendNotification()
    {
        if (selectedRole is not { } role) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.SendNotification(new()
        {
            RoleId = role.Id,
            Message = notificationMessage,
            PageUrl = string.IsNullOrWhiteSpace(notificationPageUrl) ? null : notificationPageUrl
        }, CurrentCancellationToken);

        SnackBarService.Success(Localizer[nameof(AppStrings.RoleNotificationSent)]);

        if (role.Id != selectedRole?.Id) return; // What is typed now is for another group.

        notificationMessage = null;
        notificationPageUrl = null;
    }
    //#endif

    private async Task RemoveAllUsersFromRole()
    {
        if (selectedRole is not { } role) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.RemoveAllUsersFromRole(role.Id, CurrentCancellationToken);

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
