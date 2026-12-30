//+:cnd:noEmit
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;
//#endif

namespace Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;

/// <summary>
/// The activity log's sample rows, written the way the server writes them (AppDbContext.Audit, IdentityController.Audit), the
/// same on every run of a day: the times count back from today, so "Today" and "Yesterday" stay true. The view's signed-in
/// demo user is "you"; Yas's rows are the most.
/// </summary>
public static class AuditSampleRows
{
    public static readonly AuditPersonDto Yas = new() { Id = WorkbenchClaims.UserIdOf(0), Name = "Yas" };
    public static readonly AuditPersonDto Saleh = new() { Id = WorkbenchClaims.UserIdOf(1), Name = "Saleh" };
    public static readonly AuditPersonDto Zahra = new() { Id = WorkbenchClaims.UserIdOf(2), Name = "Zahra" };
    public static readonly AuditPersonDto Mina = new() { Id = WorkbenchClaims.UserIdOf(3), Name = "Mina" };

    public static readonly AuditPersonDto[] People = [Mina, Saleh, Yas, Zahra];

    private const string YasPc = "Chrome on Windows";
    private const string YasPhone = "Safari on iPhone";
    private const string YasPcIp = "85.12.40.17";
    private const string YasPhoneIp = "31.56.210.4";
    private const string SalehIp = "94.182.33.90";
    private const string ZahraPc = "Edge on Windows";
    private const string ZahraIp = "5.160.71.22";
    private const string MinaMac = "Firefox on macOS";
    private const string MinaIp = "2.144.18.203";

    private static Guid GroupId(int number) => new(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 3]);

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

    private static IEnumerable<AuditEntryDto> Build(DateOnly today)
    {
        var offset = DateTimeOffset.Now.Offset;

        AuditEntryDto Row(int daysAgo, string time, AuditPersonDto? by, AuditAction action, AuditItemType itemType, object? itemId, string? itemTitle,
                          AuditChangeDto[] changes, string? device, string? ip, AuditPersonDto? about = null, bool alerted = false)
        {
            var at = today.AddDays(-daysAgo).ToDateTime(TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture));

            return new()
            {
                At = new DateTimeOffset(at, offset),
                UserId = by?.Id,
                UserName = by?.Name,
                UserEmail = by is null ? null : $"{by.Name!.ToLowerInvariant()}@bitfabric.co",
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

        AuditChangeDto C(string field, string? before, string? after) => new() { Field = field, Before = before, After = after };

        // Account rows are about the account's owner, whoever wrote them (IdentityController.Audit, AppDbContext.AuditAccount).
        AuditEntryDto Account(int daysAgo, string time, AuditPersonDto? by, AuditAction action, AuditPersonDto owner, AuditChangeDto[] changes,
                              string? device, string? ip, bool alerted = false)
            => Row(daysAgo, time, by, action, AuditItemType.Account, owner.Id, owner.Name, changes, device, ip, about: owner, alerted: alerted);

        // Today
        yield return Account(0, "11:48", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "WebAuthn")], YasPc, YasPcIp);
        yield return Account(0, "09:58", Saleh, AuditAction.SessionRevoked, Yas, [C("Session", "Firefox on Android · 5.120.9.44", null)], YasPhone, SalehIp);
        yield return Account(0, "03:12", null, AuditAction.SignInFailed, Yas, [C("Reason", null, "WrongPassword")], "Firefox on Linux", "45.95.147.231");
        yield return Row(0, "08:40", Yas, AuditAction.Updated, AuditItemType.Setting, "FeatureSwitches:SignUp", "FeatureSwitches:SignUp", [C("Value", "false", "true")], YasPc, YasPcIp);

        // Yesterday
        yield return Account(1, "21:05", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "Password")], "Chrome on Android", "5.120.9.44", alerted: true);
        yield return Row(1, "18:40", Yas, AuditAction.QuotaChanged, AuditItemType.UserGroup, GroupId(1), "premium", [C(AppQuotas.MaxPrivilegedSessions.Name, "3", "5")], YasPc, YasPcIp);
        yield return Row(1, "17:26", Yas, AuditAction.DataRead, AuditItemType.Table, null, "Users", [C("Columns", null, "Id, CreatedOn, EmailConfirmed"), C("Rows", null, "24")], YasPc, YasPcIp);
        yield return Row(1, "17:24", Yas, AuditAction.Viewed, AuditItemType.BackgroundJob, null, "EmailServiceJobsRunner.SendEmailJob", [C("Jobs", null, "1042, 1038")], YasPc, YasPcIp);
        yield return Row(1, "17:02", Yas, AuditAction.FeatureGranted, AuditItemType.UserGroup, GroupId(2), "early-adopters", [C("Feature", null, nameof(AppFeatures.Management.Users_View))], YasPc, YasPcIp);
        yield return Account(1, "12:00", Yas, AuditAction.PasswordChanged, Yas, [], YasPhone, YasPhoneIp);
        yield return Row(1, "10:15", Yas, AuditAction.Deleted, AuditItemType.Setting, "FeatureSwitches:BirthDateAndGender", "FeatureSwitches:BirthDateAndGender", [C("Value", "true", null)], YasPc, YasPcIp);

        // Two days ago
        yield return Account(2, "19:10", Yas, AuditAction.TwoFactorEnabled, Yas, [], YasPhone, YasPhoneIp);
        yield return Row(2, "14:02", Yas, AuditAction.Deleted, AuditItemType.User, WorkbenchClaims.UserIdOf(9), "test.user@example.com", [C("Email", "test.user@example.com", null), C("FullName", "Test user", null)], YasPc, YasPcIp);
        yield return Account(2, "13:20", Yas, AuditAction.SessionRevoked, Saleh, [C("Session", $"Firefox on Android · {SalehIp}", null)], YasPc, YasPcIp);
        yield return Account(2, "11:30", Yas, AuditAction.PersonalDataExported, Zahra, [], YasPc, YasPcIp);

        // Three days ago and before
        yield return Account(3, "20:31", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "Email")], YasPhone, YasPhoneIp);
        yield return Row(3, "11:00", Mina, AuditAction.MemberAdded, AuditItemType.UserGroup, GroupId(2), "early-adopters", [C("Member", null, "Zahra")], MinaMac, MinaIp, about: Zahra);
        yield return Row(3, "10:40", Saleh, AuditAction.MemberAdded, AuditItemType.UserGroup, GroupId(1), "premium", [C("Member", null, "Yas")], YasPc, SalehIp, about: Yas);
        //#if (multitenant == true)
        yield return Row(3, "10:12", Mina, AuditAction.MemberAdded, AuditItemType.Tenant, WorkbenchClaims.TenantId, "Amsterdam store", [C("Member", null, "Mina")], MinaMac, MinaIp, about: Mina);
        yield return Row(3, "09:50", Saleh, AuditAction.Invited, AuditItemType.Tenant, WorkbenchClaims.TenantId, "Amsterdam store", [C("Email", null, "mina@example.com")], YasPc, SalehIp);
        //#endif
        yield return Account(4, "08:20", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "Sms")], YasPhone, YasPhoneIp, alerted: true);
        yield return Account(5, "12:30", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "Password"), C("SecondFactor", null, "Authenticator")], YasPc, YasPcIp);
        yield return Account(9, "08:05", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "WebAuthn")], YasPc, YasPcIp);

        //#if (module == "Admin" || module == "Sales")
        // The products and categories of the sample store (See SampleCatalog).
        const string cups = "Stoneware cup set";
        var cupsId = SampleCatalog.ProductId(1);
        yield return Row(0, "14:52", Yas, AuditAction.Updated, AuditItemType.Product, cupsId, cups, [C("Price", "54", "48")], YasPc, YasPcIp);
        yield return Row(0, "14:31", Saleh, AuditAction.Created, AuditItemType.Product, SampleCatalog.ProductId(4), "Potted aloe", [C("Name", null, "Potted aloe"), C("Category", null, "Decor"), C("Price", null, "28")], YasPhone, SalehIp);
        yield return Row(0, "13:05", Zahra, AuditAction.Updated, AuditItemType.Product, SampleCatalog.ProductId(23), "Insulated bottle",
                         [C("DescriptionText", "Keeps a drink cold for a day.", "Cold for a day, hot for twelve hours, and it never sweats on the desk."), C("Images", null, "A matte green bottle")], ZahraPc, ZahraIp);
        yield return Row(0, "10:20", Mina, AuditAction.Deleted, AuditItemType.Product, SampleCatalog.ProductId(90), "Paper lantern", [C("Name", "Paper lantern", null), C("Category", "Lighting", null), C("Price", "24", null)], MinaMac, MinaIp);
        yield return Row(0, "09:12", Saleh, AuditAction.Updated, AuditItemType.Category, SampleCatalog.CategoryId(1), "Kitchen", [C("Color", "#E76F51", "#2A9D8F")], YasPhone, SalehIp);
        yield return Row(1, "16:15", Zahra, AuditAction.Updated, AuditItemType.Product, cupsId, cups, [C("Name", "Stoneware cups", cups)], ZahraPc, ZahraIp);
        yield return Row(1, "15:30", Saleh, AuditAction.Updated, AuditItemType.Product, cupsId, "Stoneware cups", [C("Price", "60", "54")], YasPc, SalehIp);
        yield return Row(1, "09:45", Mina, AuditAction.Created, AuditItemType.Category, SampleCatalog.CategoryId(5), "Desk", [C("Name", null, "Desk"), C("Color", null, "#5B7DB1")], MinaMac, MinaIp);
        yield return Row(2, "16:45", null, AuditAction.Updated, AuditItemType.Product, cupsId, "Stoneware cups", [C("Images", null, "Speckled stoneware cups beside a tall jar with an amber base")], null, null);
        yield return Row(2, "16:44", Saleh, AuditAction.Created, AuditItemType.Product, cupsId, "Stoneware cups", [C("Name", null, "Stoneware cups"), C("Category", null, "Kitchen"), C("Price", null, "60")], YasPc, SalehIp);
        yield return Row(2, "10:05", Zahra, AuditAction.Updated, AuditItemType.Product, SampleCatalog.ProductId(8), "Waxed canvas backpack", [C("Price", "125", "115")], ZahraPc, ZahraIp);
        yield return Row(3, "15:12", Saleh, AuditAction.Updated, AuditItemType.Product, SampleCatalog.ProductId(23), "Insulated bottle", [C("Price", "39", "36")], YasPc, SalehIp);
        yield return Row(3, "09:30", Yas, AuditAction.Updated, AuditItemType.Product, SampleCatalog.ProductId(10), "Oak wall clock",
                         [C("Price", "58", "52"), C("DescriptionText", "A quiet clock with an oak face.\nRuns on one battery.", "A quiet clock with an oak face, readable from across the room.\nRuns a year on one battery, with a silent movement that never ticks.")], YasPc, YasPcIp);
        yield return Row(5, "09:15", Mina, AuditAction.Updated, AuditItemType.Product, SampleCatalog.ProductId(3), "Leather day backpack", [C("Price", "130", "104")], MinaMac, MinaIp);
        yield return Row(7, "17:20", Yas, AuditAction.Updated, AuditItemType.Category, SampleCatalog.CategoryId(4), "Decor", [C("Name", "Decoration", "Decor")], YasPc, YasPcIp);

        // When each other product was added, at its price of that day, so every one has a history.
        foreach (var product in SampleCatalog.Products().Where(product => product.ShortId is not (1 or 4)))
        {
            var by = People[product.ShortId % People.Length];
            var price = product.ShortId switch { 8 => 125, 10 => 58, 23 => 39, _ => product.PreviousPrice ?? product.Price };

            yield return Row(today.DayNumber - DateOnly.FromDateTime(product.CreatedOn.Date).DayNumber, "10:00", by, AuditAction.Created, AuditItemType.Product, product.Id, product.Name,
                             [C("Name", null, product.Name), C("Category", null, product.CategoryName), C("Price", null, price.ToString(CultureInfo.InvariantCulture))],
                             by == Yas ? YasPc : "Chrome on Windows", by == Yas ? YasPcIp : by == Zahra ? ZahraIp : by == Mina ? MinaIp : SalehIp);
        }
        //#endif
    }
}
