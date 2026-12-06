//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.Identity;

/// <summary>
/// Deletes user sessions that can no longer be renewed. Nothing else removes one except an explicit user action, so
/// without this every sign-in from a device that was simply closed keeps its ip, city and device string forever.
/// </summary>
public partial class UserSessionsRetentionJobRunner
{
    public const string RecurringJobId = nameof(UserSessionsRetentionJobRunner);

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    [AutoInject] private ILogger<UserSessionsRetentionJobRunner> logger = default!;

    /// <summary>
    /// The period is the refresh token's own lifetime, so a row this removes could not have produced a working token
    /// anyway. An OAuth grant is a session too, and its token lives <c>OAuth:RefreshTokenExpiration</c> instead.
    /// </summary>
    public async Task EnforceRetention(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        var maxAge = (long)serverApiSettings.Identity.RefreshTokenExpiration.TotalSeconds;
        var oauthMaxAge = (long)serverApiSettings.OAuth.RefreshTokenExpiration.TotalSeconds;

        // A subquery rather than us.OAuthGrant: the navigation becomes a join, EF then deletes by ids selected from
        // UserSessions itself, and MySQL refuses a delete that reads its own table (error 1093).
        var deletedCount = await dbContext.UserSessions
            .Where(us => (now - (us.RenewedOn ?? us.StartedOn)) > (dbContext.OAuthGrants.Any(grant => grant.UserSessionId == us.Id) ? oauthMaxAge : maxAge))
            .ExecuteDeleteAsync(cancellationToken);

        if (deletedCount > 0)
        {
            logger.LogInformation("Deleted {DeletedCount} expired user session(s).", deletedCount);
        }
    }
}
