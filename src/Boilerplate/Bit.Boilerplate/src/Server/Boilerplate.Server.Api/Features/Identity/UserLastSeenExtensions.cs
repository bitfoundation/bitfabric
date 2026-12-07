//+:cnd:noEmit
using System.Security.Claims;

namespace Boilerplate.Server.Api.Features.Identity;

public static class UserLastSeenExtensions
{
    extension(AppDbContext dbContext)
    {
        /// <summary>
        /// Sets <see cref="UserDto.LastSeenOn"/> of one page of users from their newest device session, in one query, so
        /// a list shows who is online without a query per row. An authorized application's session is not the user.
        /// </summary>
        public async Task SetLastSeenOn(UserDto[] users, ClaimsPrincipal caller, CancellationToken cancellationToken)
        {
            if (users.Length == 0) return;

            var userIds = users.Select(u => u.Id).ToArray();

            var sessions = dbContext.UserSessions.Where(us => userIds.Contains(us.UserId) && us.OAuthGrant == null);

            //#if (multitenant == true)
            if (caller.HasFeature(AppFeatures.Management.Tenants_Manage_Global) is false)
            {
                // A session in another tenant would tell a tenant admin where else the user is active (See GetOnlineUsersCount).
                var tenantId = caller.GetTenantId();
                sessions = sessions.Where(us => us.TenantId == tenantId);
            }
            //#endif

            var lastSeenOn = await sessions.GroupBy(us => us.UserId)
                                           .Select(g => new { UserId = g.Key, LastSeenOn = g.Max(us => us.RenewedOn ?? us.StartedOn) })
                                           .ToDictionaryAsync(x => x.UserId, x => x.LastSeenOn, cancellationToken);

            foreach (var user in users)
            {
                user.LastSeenOn = lastSeenOn.TryGetValue(user.Id, out var seenOn) ? seenOn : null;
            }
        }
    }
}
