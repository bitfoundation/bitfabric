//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Management.Data;

/// <summary>
/// The stand-in for the app's <see cref="IRoleManagementController"/>: the app's user groups with their members, features and
/// quotas (See ManagementSamples). What a view adds, renames, gives or takes away stays there.
/// </summary>
public sealed class WorkbenchRoleManagementController(WorkbenchScenarioState scenarioState, IStringLocalizer<WorkbenchStrings> localizer)
    : WorkbenchQueryStandIn(scenarioState, "roles"), IRoleManagementController
{
    private readonly List<(RoleDto Role, HashSet<Guid> Members, List<ClaimDto> Claims)> roles =
        [.. ManagementSamples.Roles().Select(role => (role.Role, role.Members.Select(WorkbenchClaims.UserIdOf).ToHashSet(), role.Claims.ToList()))];

    private UserDto[] Users => ManagementSamples.Users(key => localizer[key]);

    public Task<PagedResponse<RoleDto>> GetRoles(CancellationToken cancellationToken)
        => Load("list", () => Paged(roles.Select(role => role.Role)
            //#if (multitenant == true)
            // Only a global admin sees the whole app's own group.
            .Where(role => role.Name is not AppRoles.GlobalAdmin || WorkbenchDemoUsers.Find(ScenarioState.Scenario.User).Role is AppRoles.GlobalAdmin)
            //#endif
            ), NoRows<RoleDto>, cancellationToken);

    public Task<PagedResponse<UserDto>> GetMembers(Guid roleId, CancellationToken cancellationToken)
        => Load("members", () => Paged(Users.Where(user => Find(roleId).Members.Contains(user.Id))), NoRows<UserDto>, cancellationToken);

    public Task<PagedResponse<UserDto>> GetNonMembers(Guid roleId, CancellationToken cancellationToken)
        => Load("non-members", () => Paged(Users.Where(user => Find(roleId).Members.Contains(user.Id) is false)), NoRows<UserDto>, cancellationToken);

    public Task<List<ClaimDto>> GetClaims(Guid roleId, CancellationToken cancellationToken)
        => Load("claims", () => Find(roleId).Claims.ToList(), () => [], cancellationToken);

    public Task<List<ClaimDto>> GetQuotaDefaults(CancellationToken cancellationToken)
        => Load("quota-defaults", ManagementSamples.QuotaDefaults, () => [], cancellationToken);

    public Task<RoleDto> Create(RoleDto roleDto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var role = new RoleDto { Id = Guid.NewGuid(), Name = roleDto.Name, NormalizedName = roleDto.Name?.ToUpperInvariant() };
            roles.Add((role, [], []));
            return role;
        }, cancellationToken);

    public Task<RoleDto> Update(RoleDto roleDto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var role = Find(roleDto.Id).Role;
            role.Name = roleDto.Name;
            role.NormalizedName = roleDto.Name?.ToUpperInvariant();
            return role;
        }, cancellationToken);

    public Task Delete(Guid roleId, CancellationToken cancellationToken)
        => Save(() => roles.RemoveAll(role => role.Role.Id == roleId), cancellationToken);

    public Task AddClaims(Guid roleId, List<ClaimDto> roleClaims, CancellationToken cancellationToken)
        => Save(() => Find(roleId).Claims.AddRange(roleClaims), cancellationToken);

    public Task UpdateClaims(Guid roleId, List<ClaimDto> roleClaims, CancellationToken cancellationToken)
        => Save(() =>
        {
            var claims = Find(roleId).Claims;
            claims.RemoveAll(claim => roleClaims.Any(changed => changed.ClaimType == claim.ClaimType));
            claims.AddRange(roleClaims);
        }, cancellationToken);

    public Task DeleteClaims(Guid roleId, List<ClaimDto> roleClaims, CancellationToken cancellationToken)
        => Save(() => Find(roleId).Claims.RemoveAll(claim => roleClaims.Any(deleted => deleted.ClaimType == claim.ClaimType && deleted.ClaimValue == claim.ClaimValue)), cancellationToken);

    public Task ToggleUserRole(UserRoleDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var members = Find(dto.RoleId).Members;
            if (members.Remove(dto.UserId) is false)
            {
                members.Add(dto.UserId);
            }
        }, cancellationToken);

    public Task RemoveAllUsersFromRole(Guid roleId, CancellationToken cancellationToken)
        => Save(() => Find(roleId).Members.Clear(), cancellationToken);

    //#if (notification == true || signalR == true)
    public Task SendNotification(SendNotificationToRoleDto dto, CancellationToken cancellationToken) => Save(() => { }, cancellationToken);
    //#endif

    private (RoleDto Role, HashSet<Guid> Members, List<ClaimDto> Claims) Find(Guid roleId) => roles.Single(role => role.Role.Id == roleId);
}
