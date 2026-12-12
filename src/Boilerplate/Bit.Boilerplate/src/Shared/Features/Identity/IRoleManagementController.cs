//+:cnd:noEmit

namespace Boilerplate.Shared.Features.Identity;

[Route("api/v1/[controller]/[action]/"), AuthorizedApi]
public interface IRoleManagementController : IAppController
{
    [HttpGet]
    Task<PagedResponse<RoleDto>> GetRoles(CancellationToken cancellationToken) => default!;

    [HttpGet("{roleId}")]
    Task<PagedResponse<UserDto>> GetMembers(Guid roleId, CancellationToken cancellationToken) => default!;

    [HttpGet("{roleId}")]
    Task<PagedResponse<UserDto>> GetNonMembers(Guid roleId, CancellationToken cancellationToken) => default!;

    [HttpGet("{roleId}")]
    Task<List<ClaimDto>> GetClaims(Guid roleId, CancellationToken cancellationToken) => default!;

    /// <summary>The number each quota takes for a user whose groups set none: the app-wide default in the server's settings.</summary>
    [HttpGet]
    Task<List<ClaimDto>> GetQuotaDefaults(CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task<RoleDto> Create(RoleDto roleDto, CancellationToken cancellationToken);

    [HttpPost]
    Task<RoleDto> Update(RoleDto roleDto, CancellationToken cancellationToken);

    [HttpDelete("{roleId}")]
    Task Delete(Guid roleId, CancellationToken cancellationToken);

    [HttpPost("{roleId}")]
    Task AddClaims(Guid roleId, List<ClaimDto> roleClaims, CancellationToken cancellationToken);

    [HttpPost("{roleId}")]
    Task UpdateClaims(Guid roleId, List<ClaimDto> roleClaims, CancellationToken cancellationToken);

    [HttpPost("{roleId}")]
    Task DeleteClaims(Guid roleId, List<ClaimDto> roleClaims, CancellationToken cancellationToken);

    [HttpPost]
    Task ToggleUserRole(UserRoleDto dto, CancellationToken cancellationToken);

    [HttpPost("{roleId}")]
    Task RemoveAllUsersFromRole(Guid roleId, CancellationToken cancellationToken);

    //#if (notification == true || signalR == true)
    [HttpPost]
    Task SendNotification(SendNotificationToRoleDto dto, CancellationToken cancellationToken);
    //#endif
}
