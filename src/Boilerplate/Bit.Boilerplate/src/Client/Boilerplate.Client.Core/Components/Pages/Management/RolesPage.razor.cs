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
    private readonly HashSet<Guid> addedUserIds = [];
    private bool isRemoveRoleFromAllUsersDialogOpen;
    private CancellationTokenSource? loadRoleDataCts;
    private AppPagedList<RoleDto> rolesList = default!;
    private AppPagedList<UserDto>? membersList;
    private AppPagedList<UserDto>? nonMembersList;


    [AutoInject] IRoleManagementController roleManagementController = default!;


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


    private async Task<PagedResponse<RoleDto>> LoadRoles(AppPagedListRequest request)
    {
        // Ordered by Id last, so rows that tie on the name keep one order from page to page.
        var query = request.ToODataQuery($"{nameof(RoleDto.Name)} asc, {nameof(RoleDto.Id)} asc", nameof(RoleDto.Name));

        return await roleManagementController.WithQuery(query).GetRoles(request.CancellationToken);
    }

    private async Task<PagedResponse<UserDto>> LoadMembers(AppPagedListRequest request)
    {
        if (selectedRole is null) return new([], 0);

        return await roleManagementController.WithQuery(UsersQuery(request)).GetMembers(selectedRole.Id, request.CancellationToken);
    }

    private async Task<PagedResponse<UserDto>> LoadNonMembers(AppPagedListRequest request)
    {
        if (selectedRole is null) return new([], 0);

        // A new search starts over, and the users added so far are members now, out of its results.
        if (request.Skip == 0) addedUserIds.Clear();

        // An added user's row stays on screen while the server's list no longer has it, so the next page starts that many
        // rows earlier, and the total still counts the rows on screen.
        var page = await roleManagementController.WithQuery(UsersQuery(request with { Skip = Math.Max(0, request.Skip - addedUserIds.Count) }))
                                                 .GetNonMembers(selectedRole.Id, request.CancellationToken);

        return new(page.Items, page.TotalCount + addedUserIds.Count);
    }

    private static string UsersQuery(AppPagedListRequest request)
    {
        return request.ToODataQuery($"{nameof(UserDto.FullName)} asc, {nameof(UserDto.Email)} asc, {nameof(UserDto.Id)} asc",
                                    nameof(UserDto.FullName), nameof(UserDto.Email), nameof(UserDto.PhoneNumber), nameof(UserDto.UserName));
    }

    private async Task RefreshData()
    {
        await SelectRole(null);

        await rolesList.RefreshAsync();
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

        // A different user group gets a fresh set of tabs (the pivot is keyed by it), so only a refresh of the same one reloads its members here.
        var isSameRole = role is not null && role.Id == selectedRole?.Id;

        selectedRole = role;
        loadedRoleId = null;
        selectedRoleClaims = [];
        addedUserIds.Clear();
        SetClaimsToFeatureNavItems();

        if (role is null) return;

        loadCts = loadRoleDataCts = new();

        if (isSameRole && membersList is not null)
        {
            await membersList.RefreshAsync();
        }

        var roleClaims = await roleManagementController.GetClaims(role.Id, loadCts.Token);

        if (ReferenceEquals(loadRoleDataCts, loadCts) is false) return; // Another user group was selected meanwhile, so these claims aren't its.

        selectedRoleClaims = roleClaims;

        var maxPrivilegedSessionsValue = selectedRoleClaims.FirstOrDefault(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS)?.ClaimValue;
        maxPrivilegedSessions = maxPrivilegedSessionsValue is null
                                ? null
                                : int.Parse(maxPrivilegedSessionsValue, CultureInfo.InvariantCulture);

        SetClaimsToFeatureNavItems();

        loadedRoleId = role.Id;
    }

    /// <summary>
    /// True only while the claims and quota on screen provably belong to the user group on screen.
    /// </summary>
    private bool IsSelectedRoleLoaded => loadedRoleId is not null && loadedRoleId == selectedRole?.Id;

    private async Task AddRole()
    {
        if (string.IsNullOrWhiteSpace(newRoleName)) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var role = await roleManagementController.Create(new RoleDto { Name = newRoleName.Trim() }, CurrentCancellationToken);

        newRoleName = null;

        await rolesList.RefreshAsync();
        await SelectRole(role);
    }

    private async Task EditRole()
    {
        if (string.IsNullOrWhiteSpace(editRoleName) || selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var role = await roleManagementController.Update(new RoleDto { Id = selectedRole.Id, Name = editRoleName.Trim() }, CurrentCancellationToken);

        selectedRole.Name = role.Name;

        await rolesList.RefreshAsync();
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

    private async Task AddMember(UserDto user)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.ToggleUserRole(new() { UserId = user.Id, RoleId = selectedRole.Id }, CurrentCancellationToken);

        // The row stays where it is, marked as added, rather than the list jumping under the pointer.
        addedUserIds.Add(user.Id);
    }

    private async Task CloseAddMembers()
    {
        addedUserIds.Clear();

        await (membersList?.RefreshAsync() ?? Task.CompletedTask);
    }

    private async Task RemoveMember(UserDto user)
    {
        if (selectedRole is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await roleManagementController.ToggleUserRole(new() { UserId = user.Id, RoleId = selectedRole.Id }, CurrentCancellationToken);

        await (membersList?.RefreshAsync() ?? Task.CompletedTask);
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

        await (membersList?.RefreshAsync() ?? Task.CompletedTask);
    }


    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (loadRoleDataCts is not null)
        {
            await loadRoleDataCts.TryCancel();
            loadRoleDataCts.Dispose();
        }

        await base.DisposeAsync(disposing);
    }
}
