//+:cnd:noEmit
using System.Security.Claims;

namespace Boilerplate.Server.Api.Features.Identity;

public static class UserLastSeenExtensions
{
    extension(AppDbContext dbContext)
    {
        /// <summary>Sets <see cref="UserDto.LastSeenOn"/> of a page of users from their newest device session, in one query.</summary>
        public async Task SetLastSeenOn(UserDto[] users, ClaimsPrincipal caller, CancellationToken cancellationToken)
        {
            if (users.Length == 0) return;

            var userIds = users.Select(u => u.Id).ToArray();

            var sessions = dbContext.UserSessions.Where(us => userIds.Contains(us.UserId) && us.OAuthGrant == null);

            //#if (multitenant == true)
            if (caller.HasFeature(AppFeatures.Management.Tenants_Manage_Global) is false)
            {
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
