using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Audit.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Audit.Data;

/// <summary>
/// The activity log's sample rows, written the way the server writes them (AppDbContext.Audit, IdentityController.Audit and
/// the items' *.Audit.cs), about the projects, alert routes, status pages and incidents of the monitoring pages' sample world
/// (MonitoringSamples) and the settings page's sample account, the same on every run of a day: the times count back from
/// today, so "Today" and "Yesterday" stay true. The view's signed-in demo user is "you"; Yas's rows are the most.
/// </summary>
public static class AuditSampleRows
{
    private sealed record Person(Guid Id, string Name, string? Email);

    private static readonly Person yas = DemoUser(0, "Yas");
    private static readonly Person saleh = DemoUser(1, "Saleh");
    private static readonly Person zahra = DemoUser(2, "Zahra");
    private static readonly Person maya = TeamMember("Maya");
    private static readonly Person daniel = TeamMember("Daniel");

    public static readonly AuditPersonDto[] People = [.. new[] { daniel, maya, saleh, yas, zahra }.Select(person => new AuditPersonDto { Id = person.Id, Name = person.Name })];

    // Yas's devices are the settings page's sessions of the sample account (See SettingsSampleAccount.Sample).
    private const string YasPc = "Chrome on Windows";
    private const string YasPcIp = "203.0.113.24";
    private const string YasPhone = "Safari on iPhone";
    private const string YasPhoneIp = "2001:db8:85a3::8a2e:370:7334";
    private const string SalehPc = "Edge on Windows";
    private const string SalehIp = "198.51.100.23";
    private const string ZahraPhone = "Safari on iPhone";
    private const string ZahraIp = "192.0.2.88";
    private const string MayaMac = "Chrome on macOS";
    private const string MayaIp = "192.0.2.19";
    private const string DanielMac = "Safari on macOS";
    private const string DanielIp = "192.0.2.35";

    /// <summary>What a row shows for a secret's value, such as a webhook's address (AppDbContext.SecretValue).</summary>
    private const string SecretValue = "••••••";

    private static AuditEntryDto[]? rows;
    private static DateOnly rowsDay;

    /// <summary>Every row until now, newest first.</summary>
    public static AuditEntryDto[] All
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Now);

            if (rows is null || rowsDay != today)
            {
                rows = [.. Build(today).OrderByDescending(row => row.At).Select((row, index) => { row.Id = new(index + 1, 0, 0, [0, 0, 0, 0, 0, 0, 0, 4]); return row; })];
                rowsDay = today;
            }

            return [.. rows.SkipWhile(row => row.At > DateTimeOffset.Now)];
        }
    }

    private static Person DemoUser(int index, string name) => new(WorkbenchClaims.UserIdOf(index), name, WorkbenchDemoUsers.Find(index).Email);

    private static Person TeamMember(string firstName)
    {
        var member = MonitoringSamples.Member(firstName);
        return new(member.UserId, member.Name, member.Email);
    }

    private static IEnumerable<AuditEntryDto> Build(DateOnly today)
    {
        var offset = DateTimeOffset.Now.Offset;

        AuditEntryDto Row(int daysAgo, string time, Person? by, AuditAction action, AuditItemType itemType, object? itemId, string? itemTitle,
                          AuditChangeDto[] changes, string? device, string? ip, Person? about = null, bool alerted = false)
        {
            var at = today.AddDays(-daysAgo).ToDateTime(TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture));

            return new()
            {
                At = new DateTimeOffset(at, offset),
                UserId = by?.Id,
                UserName = by?.Name,
                UserEmail = by?.Email,
                Action = action,
                ItemType = itemType,
                ItemId = itemId?.ToString(),
                ItemTitle = itemTitle,
                AboutUserId = about?.Id,
                Changes = [.. changes],
                Device = device,
                Ip = ip,
                Alerted = alerted
            };
        }

        // Account rows are about the account's owner, whoever wrote them (IdentityController.Audit, AppDbContext.AuditAccount).
        AuditEntryDto Account(int daysAgo, string time, Person? by, AuditAction action, Person owner, AuditChangeDto[] changes,
                              string? device, string? ip, bool alerted = false)
            => Row(daysAgo, time, by, action, AuditItemType.Account, owner.Id, owner.Name, changes, device, ip, about: owner, alerted: alerted);

        AuditChangeDto[] PasswordAndAuthenticator() => [new("Method", null, "Password"), new("SecondFactor", null, "Authenticator")];

        // Today
        yield return Row(0, "14:52", yas, AuditAction.Updated, AuditItemType.AlertRoute, MonitoringNoise.IdOf("yourapp:route:2"), "Your project",
                         [new("Address", SecretValue, SecretValue)], YasPc, YasPcIp);
        yield return Row(0, "13:05", saleh, AuditAction.Updated, AuditItemType.Setting, "Identity:MaxPrivilegedSessionsCount", nameof(AppStrings.AppSettingMaxPrivilegedSessionsCount),
                         [new("Value", "3", "5")], SalehPc, SalehIp);
        yield return Row(0, "11:40", daniel, AuditAction.Updated, AuditItemType.Incident, MonitoringNoise.IdOf("fieldnote:incident:email"), "Email not working properly",
                         [new("Updates", null, "Monitoring: The new password is deployed. Watching the next checks before we call it fixed.")], DanielMac, DanielIp);
        yield return Row(0, "10:58", daniel, AuditAction.Updated, AuditItemType.Incident, MonitoringNoise.IdOf("fieldnote:incident:email"), "Email not working properly",
                         [new("Updates", null, "Identified: Our email provider rotated the password last night. We're putting the new one in the app's settings.")], DanielMac, DanielIp);
        yield return Account(0, "10:05", saleh, AuditAction.SessionRevoked, yas, [new("Session", "Chrome on Android · 192.0.2.61", null)], SalehPc, SalehIp);
        yield return Account(0, "09:12", yas, AuditAction.SignedIn, yas, PasswordAndAuthenticator(), YasPc, YasPcIp);
        yield return Account(0, "08:30", saleh, AuditAction.SignedIn, saleh, [new("Method", null, "WebAuthn")], SalehPc, SalehIp);
        yield return Account(0, "03:12", null, AuditAction.SignInFailed, yas, [new("Reason", null, "WrongPassword")], "Chrome on Linux", "192.0.2.147");

        // Yesterday
        yield return Account(1, "21:05", yas, AuditAction.SignedIn, yas, PasswordAndAuthenticator(), YasPhone, YasPhoneIp);
        yield return Row(1, "18:26", yas, AuditAction.DataRead, AuditItemType.Table, null, "Users",
                         [new("Columns", null, "Id, CreatedOn, EmailConfirmed"), new("Rows", null, "24")], YasPc, YasPcIp);
        yield return Row(1, "18:24", yas, AuditAction.Viewed, AuditItemType.BackgroundJob, null, "EmailServiceJobsRunner.SendEmailJob",
                         [new("Jobs", null, "1042, 1038")], YasPc, YasPcIp);
        yield return Row(1, "17:20", yas, AuditAction.Updated, AuditItemType.Project, MonitoringNoise.IdOf("project:ledgerline"), "Ledgerline",
                         [new("Name", "Ledger Line", "Ledgerline")], YasPc, YasPcIp);
        yield return Account(1, "13:10", zahra, AuditAction.SignedIn, zahra, [new("Method", null, "Sms")], ZahraPhone, ZahraIp);

        // Two days ago
        yield return Row(2, "16:44", yas, AuditAction.Updated, AuditItemType.StatusPage, MonitoringNoise.IdOf("yourapp-test:status-page"), "yourapp-test",
                         [new("IsPublished", "false", "true")], YasPc, YasPcIp);
        yield return Row(2, "11:30", zahra, AuditAction.MemberAdded, AuditItemType.Tenant, WorkbenchClaims.TenantId, "Amsterdam store",
                         [new("Member", null, zahra.Name)], ZahraPhone, ZahraIp, about: zahra);
        yield return Row(2, "11:04", saleh, AuditAction.Invited, AuditItemType.Tenant, WorkbenchClaims.TenantId, "Amsterdam store",
                         [new("Email", null, "zahra@example.com")], SalehPc, SalehIp);
        yield return Account(2, "07:48", yas, AuditAction.SignedIn, yas, PasswordAndAuthenticator(), "App on Google Android 16", "198.51.100.7", alerted: true);

        // Four days ago and before
        yield return Account(4, "19:40", yas, AuditAction.SignedIn, yas, PasswordAndAuthenticator(), "Firefox on Linux", "198.51.100.82");
        yield return Row(5, "15:00", maya, AuditAction.Created, AuditItemType.Incident, MonitoringNoise.IdOf("yourapp:announcement:passkeys"), "New: sign in with a passkey",
                         [new("Updates", null, "Resolved: You can now sign in with your fingerprint or face instead of a password. Turn it on in Settings, Account.")], MayaMac, MayaIp);
        yield return Account(6, "10:15", yas, AuditAction.TwoFactorEnabled, yas, [], YasPc, YasPcIp);
        yield return Account(6, "10:02", yas, AuditAction.SignedIn, yas, [new("Method", null, "Password")], YasPc, YasPcIp);
    }
}
