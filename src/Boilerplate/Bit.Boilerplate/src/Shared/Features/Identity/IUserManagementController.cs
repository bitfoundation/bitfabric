//+:cnd:noEmit

namespace Boilerplate.Shared.Features.Identity;

[Route("api/v1/[controller]/[action]/"), AuthorizedApi]
public interface IUserManagementController : IAppController
{
    [HttpGet]
    Task<PagedResponse<UserDto>> GetUsers(CancellationToken cancellationToken) => default!;

    [HttpGet]
    Task<int> GetOnlineUsersCount(CancellationToken cancellationToken);

    [HttpGet("{userId}")]
    Task<List<UserSessionDto>> GetUserSessions(Guid userId, CancellationToken cancellationToken) => default!;

    [HttpPost("{userId}")]
    Task Delete(Guid userId, CancellationToken cancellationToken);

    [HttpPost("{userId}")]
    Task Disable(Guid userId, CancellationToken cancellationToken);

    [HttpPost("{userId}")]
    Task Enable(Guid userId, CancellationToken cancellationToken);

    [HttpPost("{id}")]
    Task RevokeUserSession(Guid id, CancellationToken cancellationToken);

    [HttpPost("{userId}")]
    Task RevokeAllUserSessions(Guid userId, CancellationToken cancellationToken);

    [HttpGet("{userId}")]
    Task<UserClaimsDto> GetClaims(Guid userId, CancellationToken cancellationToken);

    [HttpPost("{userId}")]
    Task AddClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken);

    [HttpPost("{userId}")]
    Task UpdateClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken);

    [HttpPost("{userId}")]
    Task DeleteClaims(Guid userId, List<ClaimDto> claims, CancellationToken cancellationToken);

    /// <summary>
    /// <inheritdoc cref="IUserController.ExportPersonalDataUri" path="/summary"/>
    /// <para>The user id is appended as a route segment.</para>
    /// </summary>
    public const string ExportPersonalDataUri = "api/v1/UserManagement/ExportPersonalData";
}
