//+:cnd:noEmit

using System.ComponentModel;

namespace Boilerplate.Client.Core.Components.Pages.Management;

public partial class RolesPage
{
    private RoleDto? selectedRole;
    private Guid? loadedRoleId;
    private string? newRoleName;
    private string? editRoleName;
    private bool isDeleteDialogOpen;
    private bool isNewRoleDialogOpen;
    private bool isRenameDialogOpen;
    private bool isAddMembersDialogOpen;
    private int? maxPrivilegedSessions;
    private List<BitNavItem> featureNavItems = [];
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
    private BitSearchBox searchBox = default!;
    private BitVirtualize<RoleDto> rolesList = default!;
    private BitVirtualize<UserDto>? membersList;
    private BitVirtualize<UserDto>? nonMembersList;
    private ButilSubscription[] searchShortcuts = [];


    [AutoInject] IRoleManagementController roleManagementController = default!;
    [AutoInject] Keyboard keyboard = default!;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        // Only surface the features the current user actually holds
        var authState = await AuthenticationStateTask;
        var features = AppFeatures.GetGlobalAdminFeatures().Where(f => authState.User.HasFeature(f.Value));

        featureNavItems = [.. features.GroupBy(p => p.Group).Select(g => new BitNavItem
        {
            Text = g.Key.Name,
            ChildItems = [.. g.Select(p => new BitNavItem
            {
                Key = p.Value,
                Text = p.Name,
                Title = p.Group.GetField(p.Name)!.GetCustomAttribute<DescriptionAttribute>()?.Description
            })]
        })];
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

            rolesCount = page.TotalCount;

            return new(page.Items, (int)page.TotalCount);
        }
        catch (Exception exp)
        {
            ExceptionHandler.Handle(exp);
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
        ["onfocus"] = EventCallback.Factory.Create(this, WrapHandled(() => SelectRole(role)))
    };

    private async ValueTask<BitVirtualizeItemsProviderResult<UserDto>> LoadMembers(BitVirtualizeItemsProviderRequest request)
    {
        if (selectedRole is null) return new([], 0);

        try
        {
            var page = await roleManagementController.WithQuery(UserDto.ListQuery(membersSearchText, request.StartIndex, request.Count))
                                                     .GetMembers(selectedRole.Id, request.CancellationToken);

            membersCount = page.TotalCount;

            return new(page.Items, (int)page.TotalCount);
        }
        catch (Exception exp)
        {
            ExceptionHandler.Handle(exp);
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

            nonMembersCount = page.TotalCount + addedUsers.Count;

            return new(rows, (int)nonMembersCount);
        }
        catch (Exception exp)
        {
            ExceptionHandler.Handle(exp);
            return new([], 0);
        }
    }

    private async Task RefreshData()
    {
        await SelectRole(null);

        await rolesList.RefreshDataAsync(() => rolesCount);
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
        }

        selectedRole = role;
        loadedRoleId = null;
        selectedRoleClaims = [];
        SetClaimsToFeatureNavItems();

        if (role is null) return;

        loadCts = loadRoleDataCts = new();

        if (isSameRole && membersList is not null)
        {
            await membersList.RefreshDataAsync(() => membersCount);
        }

        var roleClaims = await roleManagementController.GetClaims(role.Id, loadCts.Token);

        if (ReferenceEquals(loadRoleDataCts, loadCts) is false) return;

        selectedRoleClaims = roleClaims;

        var maxPrivilegedSessionsValue = selectedRoleClaims.FirstOrDefault(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS)?.ClaimValue;
        maxPrivilegedSessions = maxPrivilegedSessionsValue is null
                                ? null
                                : int.Parse(maxPrivilegedSessionsValue, CultureInfo.InvariantCulture);

        SetClaimsToFeatureNavItems();

        loadedRoleId = role.Id;
    }

    private bool IsSelectedRoleLoaded => loadedRoleId is not null && loadedRoleId == selectedRole?.Id;

    private async Task AddRole()
    {
        if (string.IsNullOrWhiteSpace(newRoleName)) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var role = await roleManagementController.Create(new RoleDto { Name = newRoleName.Trim() }, CurrentCancellationToken);

        newRoleName = null;

        await rolesList.RefreshDataAsync(() => rolesCount);
        await SelectRole(role);
    }

    private async Task EditRole()
    {
        if (string.IsNullOrWhiteSpace(editRoleName) || selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var role = await roleManagementController.Update(new RoleDto { Id = selectedRole.Id, Name = editRoleName.Trim() }, CurrentCancellationToken);

        selectedRole.Name = role.Name;

        await rolesList.RefreshDataAsync(() => rolesCount);
    }

    private async Task DeleteRole()
    {
        if (selectedRole is null) return;
        if (AppRoles.IsBuiltInRole(selectedRole.Name)) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.Delete(selectedRole.Id, CurrentCancellationToken);

        await RefreshData();
    }

    private async Task AddFeatures(BitNavItem parent)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var itemsToAdd = parent.ChildItems.Where(ci => IsFeatureAssigned(ci) is false);

        var dtos = itemsToAdd.Select(i => new ClaimDto
        {
            ClaimValue = i.Key,
            ClaimType = AppClaimTypes.FEATURES
        }).ToList();

        if (dtos.Count == 0) return;

        await roleManagementController.AddClaims(selectedRole.Id, dtos, CurrentCancellationToken);

        selectedRoleClaims.AddRange(dtos);

        SetClaimsToFeatureNavItems();
    }

    private async Task DeleteFeatures(BitNavItem parent)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var itemsToDelete = parent.ChildItems.Where(IsFeatureAssigned)
                                  .Select(i => i.Data)
                                  .Where(d => d is ClaimDto)
                                  .Select(d => (d as ClaimDto)!)
                                  .ToList();

        if (itemsToDelete.Count == 0) return;

        await roleManagementController.DeleteClaims(selectedRole.Id, itemsToDelete, CurrentCancellationToken);

        foreach (var claim in itemsToDelete)
        {
            selectedRoleClaims.Remove(claim);
        }

        SetClaimsToFeatureNavItems();
    }

    private async Task ToggleFeature(BitNavItem item)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var roleId = selectedRole.Id;

        if (IsFeatureAssigned(item))
        {
            if (item.Data is not ClaimDto claim) return;

            await roleManagementController.DeleteClaims(roleId, [new ClaimDto { ClaimType = claim.ClaimType, ClaimValue = claim.ClaimValue }], CurrentCancellationToken);

            selectedRoleClaims.Remove(claim);
        }
        else
        {
            ClaimDto dto = new()
            {
                ClaimValue = item.Key,
                ClaimType = AppClaimTypes.FEATURES,
            };

            await roleManagementController.AddClaims(roleId, [dto], CurrentCancellationToken);

            selectedRoleClaims.Add(dto);
        }

        SetClaimsToFeatureNavItems();
    }

    private async Task AddMember(UserDto user, int index)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.ToggleUserRole(new() { UserId = user.Id, RoleId = selectedRole.Id }, CurrentCancellationToken);

        addedUsers[index] = user;
    }

    private async Task CloseAddMembers()
    {
        addedUsers.Clear();
        nonMembersSearchText = null;

        await (membersList?.RefreshDataAsync(() => membersCount) ?? Task.CompletedTask);
    }

    private async Task RemoveMember(UserDto user)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.ToggleUserRole(new() { UserId = user.Id, RoleId = selectedRole.Id }, CurrentCancellationToken);

        await (membersList?.RefreshDataAsync(() => membersCount) ?? Task.CompletedTask);
    }

    private async Task SaveMaxPrivilegedSessions()
    {
        if (selectedRole is null) return;

        var claim = selectedRoleClaims.SingleOrDefault(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS);

        // An empty field means "no quota of its own, fall back to AppSettings.Identity.MaxPrivilegedSessionsCount", which
        // is expressed by removing the claim. Without this the quota could be set but never taken back off a role.
        if (maxPrivilegedSessions.HasValue is false)
        {
            if (claim is null) return;

            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

            await roleManagementController.DeleteClaims(selectedRole.Id,
                                                        [new ClaimDto { ClaimType = claim.ClaimType, ClaimValue = claim.ClaimValue }],
                                                        CurrentCancellationToken);

            selectedRoleClaims.Remove(claim);

            return;
        }

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var roleId = selectedRole.Id;

        ClaimDto dto = new()
        {
            ClaimType = AppClaimTypes.MAX_PRIVILEGED_SESSIONS,
            ClaimValue = maxPrivilegedSessions.Value.ToString(CultureInfo.InvariantCulture),
        };

        if (claim is not null)
        {
            await roleManagementController.UpdateClaims(roleId, [dto], CurrentCancellationToken);

            claim.ClaimValue = dto.ClaimValue;
        }
        else
        {
            await roleManagementController.AddClaims(roleId, [dto], CurrentCancellationToken);

            selectedRoleClaims.Add(dto);
        }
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

    private bool IsFeatureAssigned(BitNavItem item)
    {
        if (IsSelectedRoleLoaded is false) return false;

        if (item.ChildItems.Count == 0)
            return selectedRoleClaims.Any(p => p.ClaimValue == item.Key);

        return item.ChildItems.Any(IsFeatureAssigned);
    }

    private void SetClaimsToFeatureNavItems()
    {
        foreach (var item in featureNavItems.SelectMany(i => i.ChildItems))
        {
            item.Data = selectedRoleClaims.FirstOrDefault(p => p.ClaimValue == item.Key);
        }
    }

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

        await (membersList?.RefreshDataAsync(() => membersCount) ?? Task.CompletedTask);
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
