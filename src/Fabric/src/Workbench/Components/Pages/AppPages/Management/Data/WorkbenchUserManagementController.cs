using Bit.Fabric.Shared.Features.Identity;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Settings.Data;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Management.Data;

/// <summary>
/// The stand-in for the app's <see cref="IUserManagementController"/>: the sample users (See ManagementSamples), the devices
/// each is signed in on, and the features and quotas each has, of their own and through their groups. What a view deletes,
/// disables, signs out, gives or takes away stays there.
/// </summary>
public sealed class WorkbenchUserManagementController(WorkbenchScenarioState scenarioState, Bit.Fabric.Client.Core.ClientCoreSettings settings, IStringLocalizer<WorkbenchStrings> localizer)
    : WorkbenchQueryStandIn(scenarioState, "users"), IUserManagementController
{
    private readonly HashSet<Guid> deleted = [];
    private readonly HashSet<Guid> disabledAccounts = [WorkbenchClaims.UserIdOf(5)];
    private readonly HashSet<Guid> disabledInTenant = [WorkbenchClaims.UserIdOf(4)];
    private static readonly Guid otherTenantsUserId = WorkbenchClaims.UserIdOf(ManagementSamples.OtherTenantsUser);
    private readonly HashSet<Guid> revokedSessions = [];
    private readonly Dictionary<Guid, List<ClaimDto>> claims = [];

    private IEnumerable<UserDto> Users => ManagementSamples.Users(key => localizer[key], ScenarioState.Scenario).Where(user => deleted.Contains(user.Id) is false
        && (IsGlobalAdmin || user.Id != otherTenantsUserId)).Select(user =>
    {
        user.DisabledOn = disabledAccounts.Contains(user.Id) ? DateTimeOffset.UtcNow : null;
        user.DisabledInTenantOn = disabledInTenant.Contains(user.Id) ? DateTimeOffset.UtcNow : null;
        user.LastSeenOn = IsDisabled(user.Id) ? null : user.LastSeenOn;
        return user;
    });

    public Task<PagedResponse<UserDto>> GetUsers(CancellationToken cancellationToken)
        => Load("list", () => Paged(Users), NoRows<UserDto>, cancellationToken);

    public Task<int> GetOnlineUsersCount(CancellationToken cancellationToken)
        => Load("online", () => Users.Count(user => user.LastSeenOn >= DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeSeconds()), () => 0, cancellationToken);

    public Task<List<UserSessionDto>> GetUserSessions(Guid userId, CancellationToken cancellationToken)
        => Load("sessions", () => SettingsSampleAccount.Sample(0, string.Empty, DateTimeOffset.UtcNow).Sessions
                                                       .Where(session => IsDisabled(userId) is false && revokedSessions.Contains(SessionId(userId, session.Id)) is false)
                                                       .Select(session => { session.Id = SessionId(userId, session.Id); return session; })
                                                       .ToList(),
                () => [], cancellationToken);

    public Task Delete(Guid userId, CancellationToken cancellationToken) => Save(() => deleted.Add(userId), cancellationToken);

    public async Task Disable(Guid userId, CancellationToken cancellationToken)
    {
        await RevokeAllUserSessions(userId, cancellationToken);
        if (IsGlobalAdmin is false)
        {
            disabledInTenant.Add(userId);
            return;
        }
        disabledAccounts.Add(userId);
    }

    public Task Enable(Guid userId, CancellationToken cancellationToken)
        => Save(() =>
        {
            if (IsGlobalAdmin is false || disabledAccounts.Contains(userId) is false)
            {
                disabledInTenant.Remove(userId);
                return;
            }
            disabledAccounts.Remove(userId);
        }, cancellationToken);

    private bool IsDisabled(Guid userId) => disabledAccounts.Contains(userId) || disabledInTenant.Contains(userId);

    private bool IsGlobalAdmin => WorkbenchDemoUsers.Find(ScenarioState.Scenario.User).Role is AppRoles.GlobalAdmin;

    public Task RevokeUserSession(Guid id, CancellationToken cancellationToken) => Save(() => revokedSessions.Add(id), cancellationToken);

    public Task RevokeAllUserSessions(Guid userId, CancellationToken cancellationToken)
        => Save(() =>
        {
            // As the server's: a connected app keeps its access, and the session that asks stays signed in.
            foreach (var session in SettingsSampleAccount.Sample(0, string.Empty, DateTimeOffset.UtcNow).Sessions
                .Where(session => session.OAuthClientName is null && (session.Id != WorkbenchClaims.CurrentSessionId || userId != WorkbenchClaims.UserIdOf(ScenarioState.Scenario.User))))
            {
                revokedSessions.Add(SessionId(userId, session.Id));
            }
        }, cancellationToken);

    public Task<UserClaimsDto> GetClaims(Guid userId, CancellationToken cancellationToken)
        => Load("claims", () => new UserClaimsDto
        {
            Groups = [.. ManagementSamples.Roles().Where(role => role.Members.Any(index => WorkbenchClaims.UserIdOf(index) == userId)).Select(role => role.Role)],
            IsInTenant = userId != otherTenantsUserId,
            Claims = [.. ClaimsOf(userId)],
            GroupClaims = [.. ManagementSamples.Roles().Where(role => role.Members.Any(index => WorkbenchClaims.UserIdOf(index) == userId))
                                                    .SelectMany(role => ManagementSamples.ImpliedBy(role.Role.Name!, settings).Concat(role.Claims)
                                                                                         .Select(claim => new UserGroupClaimDto { RoleName = role.Role.Name, ClaimType = claim.ClaimType, ClaimValue = claim.ClaimValue }))]
        }, () => new UserClaimsDto(), cancellationToken);

    public Task AddClaims(Guid userId, List<ClaimDto> added, CancellationToken cancellationToken)
        => Save(() => ClaimsOf(userId).AddRange(added), cancellationToken);

    public Task UpdateClaims(Guid userId, List<ClaimDto> changed, CancellationToken cancellationToken)
        => Save(() =>
        {
            var own = ClaimsOf(userId);
            own.RemoveAll(claim => changed.Any(c => c.ClaimType == claim.ClaimType));
            own.AddRange(changed);
        }, cancellationToken);

    public Task DeleteClaims(Guid userId, List<ClaimDto> removed, CancellationToken cancellationToken)
        => Save(() => ClaimsOf(userId).RemoveAll(claim => removed.Any(r => r.ClaimType == claim.ClaimType && r.ClaimValue == claim.ClaimValue)), cancellationToken);

    private List<ClaimDto> ClaimsOf(Guid userId) => claims.TryGetValue(userId, out var own) ? own : claims[userId] = [];

    /// <summary>A session of this user: the sample sessions are the same for everyone, so their ids are made the user's own.</summary>
    private static Guid SessionId(Guid userId, Guid sessionId) => new([.. userId.ToByteArray().Take(8), .. sessionId.ToByteArray().Take(8)]);
}
