using System.ComponentModel;

namespace Bit.Fabric.Server.Api.Features.Monitoring;

public partial class ProjectMonitoringMcpTools
{
    private const int MaxActivityRows = 200;

    [McpServerTool(Name = nameof(GetActivity), Title = "Read the team's activity log", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Reads the activity log of the user's team, as its Activity log page shows it, newest first: who did what and when, from which device and IP, the item it was about and each field's value before and after. A key, a token or a webhook's address shows as changed, never with its value. It covers the team's members and its settings, sign-ins, failed sign-ins, password and two-factor changes, ended sessions, and the team's projects, their environments' settings, alert routes, maintenance windows, the team's posts on incidents, status pages, SLA and scan settings, and licenses; a row without a person is bit Fabric's own work. It needs the View the activity log feature, which a team's admins have. In bit Fabric's own chat the app may first ask the user to confirm it's them, by itself, so don't ask for that in the conversation. Use it for questions such as \"who changed the alerts of Todo?\" or \"what did Sara do this week?\".")]
    public async Task<JsonElement> GetActivity(
        [Description("The start of the period, in ISO 8601 with its offset, such as 2026-11-01T00:00:00+01:00. 30 days before the end when left out.")] DateTimeOffset? from = null,
        [Description("The end of the period, in ISO 8601 with its offset. Now when left out.")] DateTimeOffset? to = null,
        [Description("Only what one person did: their name, part of it, or their email, as the user says it, or their user id.")] string? person = null,
        [Description("Only rows about one kind of item: Account (someone's sign-ins and security), User, UserGroup, Setting (the App settings page), Tenant (the team and its members), Project, Monitoring (an environment's settings), AlertRoute, MaintenanceWindow, Incident (the team's posts on incidents), StatusPage, StatusComponent, SlaSettings, ScanSettings, License, or a global admin's in the whole app's log: BackgroundJob or Table (one of the database).")] AuditItemType? itemType = null,
        [Description("Only one action: Created, Updated, Deleted, SignedIn, SignInFailed, PasswordChanged, TwoFactorEnabled, TwoFactorDisabled, SessionRevoked, FeatureGranted, FeatureRevoked, QuotaChanged, MemberAdded, MemberRemoved, PersonalDataExported, Viewed (a background job's arguments read) or DataRead (a table's rows read by a global admin's AI).")] AuditAction? action = null,
        [Description("How many of the newest rows to skip, to read the next page.")] int skip = 0,
        [Description("How many rows to return, at most 200.")] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        if ((await authorizationService.AuthorizeAsync(User, AppFeatures.Management.Audit_View)).Succeeded is false)
            return Result(new Problem("The user can't view their team's activity log: a team admin gives them the View the activity log feature in Users or User groups."));

        if (await ElevatedAccessRefusal(cancellationToken) is { } unconfirmed)
            return Result(unconfirmed);

        var until = to ?? timeProvider.GetUtcNow();
        var since = from ?? until.AddDays(-30);

        if (since > until)
            return Result(new Problem("The period has to start before it ends."));

        var rows = AuditController.TenantRows(dbContext, User).Where(e => e.At >= since && e.At <= until);

        if (itemType is { } type)
        {
            rows = rows.Where(e => e.ItemType == type);
        }

        if (action is { } act)
        {
            rows = rows.Where(e => e.Action == act);
        }

        if (string.IsNullOrWhiteSpace(person) is false)
        {
            var wanted = person.Trim().ToLowerInvariant();
            var id = Guid.TryParse(wanted, out var parsed) ? parsed : (Guid?)null;
            var actors = AuditController.TenantRows(dbContext, User).Where(e => e.UserId != null).Select(e => e.UserId!.Value);

            List<Guid> people = await dbContext.Users.AsNoTracking()
                .Where(user => actors.Contains(user.Id))
                .Where(user => user.Id == id
                               || (user.Email != null && user.Email.ToLower() == wanted)
                               || (user.FullName != null && user.FullName.ToLower().Contains(wanted))
                               || (user.UserName != null && user.UserName.ToLower() == wanted))
                .Select(user => user.Id)
                .ToListAsync(cancellationToken);

            if (people is [])
                return Result(new Problem($"Nobody named or with the email \"{person.Trim()}\" has done anything in the team's activity log."));

            rows = rows.Where(e => e.UserId != null && people.Contains(e.UserId.Value));
        }

        take = Math.Clamp(take, 1, MaxActivityRows);
        skip = Math.Max(skip, 0);

        var total = await rows.CountAsync(cancellationToken);

        var page = await AuditController.Project(dbContext, rows.OrderByDescending(e => e.At).ThenByDescending(e => e.Id).Skip(skip).Take(take), viewerId: null)
            .ToListAsync(cancellationToken);

        return Result(new ActivityList(await TeamName(cancellationToken), since.ToUniversalTime(), until.ToUniversalTime(), total, skip + page.Count < total,
            [.. page.Select(row => new ActivityRow(
                row.At,
                row.UserName ?? (row.UserId is null ? "bit Fabric" : null),
                row.UserEmail,
                $"{row.Action}",
                $"{row.ItemType}",
                row.ItemTitle,
                row.ItemId,
                row.AboutUserId == row.UserId ? null : row.AboutUserName,
                [.. row.Changes.Select(change => new ActivityChange(change.Field, change.Before, change.After))],
                row.Device,
                row.Ip))]));
    }

    /// <summary>
    /// <c>Team</c>: The team whose log it is. <c>Total</c>: the rows in the period and filters, of which these are a page;
    /// <c>HasMore</c> when a later call with a larger skip reads more.
    /// </summary>
    public sealed record ActivityList(string? Team, DateTimeOffset From, DateTimeOffset To, int Total, bool HasMore, ActivityRow[] Rows);

    /// <summary>
    /// <c>Who</c>: who did it; bit Fabric for its own work, such as a background job. <c>About</c>: the person whose account
    /// it touched, when it isn't who did it.
    /// </summary>
    public sealed record ActivityRow(DateTimeOffset At, string? Who, string? WhoEmail, string Action, string ItemType, string? Item, string? ItemId, string? About, ActivityChange[] Changes, string? Device, string? Ip);

    /// <summary>A field's value before and after; null where it had none, as for an item created or deleted.</summary>
    public sealed record ActivityChange(string Field, string? Before, string? After);
}
