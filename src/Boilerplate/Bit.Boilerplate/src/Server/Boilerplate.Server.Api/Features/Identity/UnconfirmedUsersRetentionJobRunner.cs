//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.Identity;

/// <summary>
/// Deletes accounts that were auto-provisioned by <c>SignIn</c> / <c>SendOtp</c> and never confirmed. Anyone can post a
/// stranger's e-mail or phone to those anonymous endpoints, so without this the row is kept forever with no lawful
/// basis for holding it.
/// </summary>
public partial class UnconfirmedUsersRetentionJobRunner
{
    public const string RecurringJobId = nameof(UnconfirmedUsersRetentionJobRunner);

    //#if (multitenant == true)
    /// <summary>An account a tenant's invitation made waits this long for its owner, since the invitation goes with it.</summary>
    private static readonly TimeSpan InvitedUsersRetention = TimeSpan.FromDays(30);

    //#endif
    private const int BatchSize = 500;

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private UserErasureService userErasureService = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    [AutoInject] private ILogger<UnconfirmedUsersRetentionJobRunner> logger = default!;

    public async Task EnforceRetention(CancellationToken cancellationToken)
    {
        var retention = serverApiSettings.Identity.UnconfirmedUsersRetention;

        // Zero would delete every account the moment it is created; a misconfiguration, not a policy.
        if (retention <= TimeSpan.Zero)
            throw new InvalidOperationException($"{nameof(AppIdentityOptions.UnconfirmedUsersRetention)} must be greater than zero.");

        var createdBefore = timeProvider.GetUtcNow() - retention;
        //#if (multitenant == true)
        var invitedBefore = timeProvider.GetUtcNow() - InvitedUsersRetention;
        //#endif

        while (await DeleteBatch(createdBefore,
            //#if (multitenant == true)
            invitedBefore,
            //#endif
            cancellationToken) is BatchSize) { }
    }

    /// <summary>How many it deleted: fewer than a batch once none is left, or when another worker deletes them too.</summary>
    private async Task<int> DeleteBatch(DateTimeOffset createdBefore,
        //#if (multitenant == true)
        DateTimeOffset invitedBefore,
        //#endif
        CancellationToken cancellationToken)
    {
        // The three conditions mirror AppUserConfirmation.IsConfirmedAsync, plus "never signed in": a session means the
        // account is in use, and an external login is a confirmation in itself even with no e-mail or phone confirmed.
        var expiredUserIds = await dbContext.Users
            .Where(user => user.EmailConfirmed == false
                        && user.PhoneNumberConfirmed == false
                        && user.Logins.Any() == false
                        && user.Sessions.Any() == false
                        //#if (multitenant == true)
                        && (user.CreatedOn < invitedBefore || user.TenantMemberships.Any() == false)
                        //#endif
                        && user.CreatedOn < createdBefore)
            .OrderBy(user => user.CreatedOn)
            .Take(BatchSize)
            .Select(user => user.Id)
            .ToArrayAsync(cancellationToken);

        var deletedCount = 0;

        // Through the erasure service rather than a bulk delete, so a store added there is covered here too.
        foreach (var userId in expiredUserIds)
        {
            try
            {
                await userErasureService.Erase(userId, exceptSessionId: null, cancellationToken);
                deletedCount++;
            }
            catch (ResourceNotFoundException)
            {
                // Another worker read the same batch and got there first; the rest of this one still has to run.
            }
        }

        if (deletedCount > 0)
        {
            logger.LogInformation("Deleted {DeletedCount} unconfirmed user(s).", deletedCount);
        }

        return deletedCount;
    }
}
