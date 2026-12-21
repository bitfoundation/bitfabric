//+:cnd:noEmit
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;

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

    //#if (module == "Admin" || module == "Sales")
    /// <summary>The sample catalog the rows are about, which the Products page lists (See WorkbenchProductController).</summary>
    public static readonly (Guid Id, string Name, string Category, decimal Price)[] Products =
    [
        (ProductId(1), "Model 3", "Tesla", 39_990),
        (ProductId(2), "Model Y", "Tesla", 44_990),
        (ProductId(3), "Mustang Mach-E", "Ford", 39_995),
        (ProductId(4), "F-150 Lightning", "Ford", 54_995),
        (ProductId(5), "Leaf", "Nissan", 27_800),
        (ProductId(6), "Ariya", "Nissan", 39_770),
        (ProductId(7), "EQS 450+", "Benz", 99_900),
        (ProductId(8), "EQE 350", "Benz", 74_900),
        (ProductId(9), "iX xDrive50", "BMW", 87_250),
        (ProductId(10), "i4 eDrive40", "BMW", 57_900)
    ];

    /// <summary>The catalog's categories, its brands, by the number of their id (See CategoryId).</summary>
    public static readonly (int Number, string Name, string Color)[] Brands =
    [
        (1, "Tesla", "#CC0000"),
        (2, "Ford", "#1F4E9C"),
        (3, "Benz", "#5F6368"),
        (4, "Nissan", "#C3002F"),
        (5, "BMW", "#1C69D4"),
        (6, "Rivian", "#F5A623")
    ];

    public static Guid ProductId(int number) => new(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1]);

    public static Guid CategoryId(int number) => new(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 2]);
    //#endif

    private static Guid GroupId(int number) => new(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 3]);

    private static AuditEntryDto[]? rows;
    private static DateOnly rowsDay;

    /// <summary>Every row, newest first.</summary>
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

            return rows;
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
                AboutUserName = about?.Name,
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
        yield return Row(1, "17:02", Yas, AuditAction.FeatureGranted, AuditItemType.UserGroup, GroupId(2), "early-adopters", [C("Feature", null, nameof(AppFeatures.Management.Users_View))], YasPc, YasPcIp);
        yield return Account(1, "12:00", Yas, AuditAction.PasswordChanged, Yas, [], YasPhone, YasPhoneIp);
        yield return Row(1, "10:15", Yas, AuditAction.Deleted, AuditItemType.Setting, "FeatureSwitches:BirthDateAndGender", "FeatureSwitches:BirthDateAndGender", [C("Value", "true", null)], YasPc, YasPcIp);

        // Two days ago
        yield return Account(2, "19:10", Yas, AuditAction.TwoFactorEnabled, Yas, [], YasPhone, YasPhoneIp);
        yield return Row(2, "14:02", Yas, AuditAction.Deleted, AuditItemType.User, WorkbenchClaims.UserIdOf(9), "test.user@example.com", [C("Email", "test.user@example.com", null), C("FullName", "Test user", null)], YasPc, YasPcIp);
        yield return Account(2, "13:20", Yas, AuditAction.SessionRevoked, Saleh, [C("Session", $"Firefox on Android · {SalehIp}", null)], YasPc, YasPcIp);
        yield return Account(2, "11:30", Zahra, AuditAction.PersonalDataExported, Yas, [], ZahraPc, ZahraIp);

        // Three days ago and before
        yield return Account(3, "20:31", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "Email")], YasPhone, YasPhoneIp);
        yield return Row(3, "11:00", Mina, AuditAction.MemberAdded, AuditItemType.UserGroup, GroupId(2), "early-adopters", [C("Member", null, "Zahra")], MinaMac, MinaIp, about: Zahra);
        yield return Row(3, "10:40", Saleh, AuditAction.MemberAdded, AuditItemType.UserGroup, GroupId(1), "premium", [C("Member", null, "Yas")], YasPc, SalehIp, about: Yas);
        yield return Account(4, "08:20", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "Sms")], YasPhone, YasPhoneIp);
        yield return Account(5, "12:30", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "Password"), C("SecondFactor", null, "Authenticator")], YasPc, YasPcIp);
        yield return Account(9, "08:05", Yas, AuditAction.SignedIn, Yas, [C("Method", null, "WebAuthn")], YasPc, YasPcIp);

        //#if (module == "Admin" || module == "Sales")
        var model3 = ProductId(1);
        yield return Row(0, "14:52", Yas, AuditAction.Updated, AuditItemType.Product, model3, "Model 3", [C("Price", "42990", "39990")], YasPc, YasPcIp);
        yield return Row(0, "14:31", Saleh, AuditAction.Created, AuditItemType.Product, ProductId(9), "iX xDrive50", [C("Name", null, "iX xDrive50"), C("Category", null, "BMW"), C("Price", null, "87250")], YasPhone, SalehIp);
        yield return Row(0, "13:05", Zahra, AuditAction.Updated, AuditItemType.Product, ProductId(5), "Leaf",
                         [C("DescriptionText", "Nissan's first electric hatchback.", "Nissan's electric hatchback, now with a 62 kWh battery."), C("HasPrimaryImage", "false", "true")], ZahraPc, ZahraIp);
        yield return Row(0, "10:20", Mina, AuditAction.Deleted, AuditItemType.Product, ProductId(11), "Mustang Mach 1 (2019)", [C("Name", "Mustang Mach 1 (2019)", null), C("Category", "Ford", null), C("Price", "52400", null)], MinaMac, MinaIp);
        yield return Row(0, "09:12", Saleh, AuditAction.Updated, AuditItemType.Category, CategoryId(1), "Tesla", [C("Color", "#E31937", "#CC0000")], YasPhone, SalehIp);
        yield return Row(1, "16:15", Zahra, AuditAction.Updated, AuditItemType.Product, model3, "Model 3", [C("Name", "Model 3 LR", "Model 3")], ZahraPc, ZahraIp);
        yield return Row(1, "15:30", Saleh, AuditAction.Updated, AuditItemType.Product, model3, "Model 3 LR", [C("Price", "44990", "42990")], YasPc, SalehIp);
        yield return Row(1, "09:45", Mina, AuditAction.Created, AuditItemType.Category, CategoryId(6), "Rivian", [C("Name", null, "Rivian"), C("Color", null, "#F5A623")], MinaMac, MinaIp);
        yield return Row(2, "16:45", null, AuditAction.Updated, AuditItemType.Product, model3, "Model 3 LR", [C("PrimaryImageAltText", null, "Red Tesla Model 3 sedan, front three-quarter view")], null, null);
        yield return Row(2, "16:44", Saleh, AuditAction.Created, AuditItemType.Product, model3, "Model 3 LR", [C("Name", null, "Model 3 LR"), C("Category", null, "Tesla"), C("Price", null, "44990")], YasPc, SalehIp);
        yield return Row(2, "10:05", Zahra, AuditAction.Updated, AuditItemType.Product, ProductId(7), "EQS 450+", [C("Price", "104400", "99900")], ZahraPc, ZahraIp);
        yield return Row(3, "15:12", Saleh, AuditAction.Updated, AuditItemType.Product, ProductId(5), "Leaf", [C("Price", "28140", "27800")], YasPc, SalehIp);
        yield return Row(3, "09:30", Yas, AuditAction.Updated, AuditItemType.Product, ProductId(10), "i4 eDrive40",
                         [C("Price", "59400", "57900"), C("DescriptionText", "BMW's electric Gran Coupé.\nUp to 490 km on a charge, with room for five.", "BMW's electric Gran Coupé.\nUp to 510 km on a charge, with room for five, and 30 minutes from 10% to 80%.")], YasPc, YasPcIp);
        yield return Row(5, "09:15", Mina, AuditAction.Updated, AuditItemType.Product, ProductId(3), "Mustang Mach-E", [C("Price", "41995", "39995")], MinaMac, MinaIp);
        yield return Row(7, "17:20", Yas, AuditAction.Updated, AuditItemType.Category, CategoryId(3), "Benz", [C("Name", "Mercedes", "Benz")], YasPc, YasPcIp);

        // When each product of the catalog was added, so every one has a history.
        foreach (var (id, name, category, price, daysAgo, by) in new (Guid, string, string, decimal, int, AuditPersonDto)[]
        {
            (ProductId(2), "Model Y", "Tesla", 44_990, 5, Saleh),
            (ProductId(3), "Mustang Mach-E", "Ford", 41_995, 6, Mina),
            (ProductId(4), "F-150 Lightning", "Ford", 54_995, 6, Mina),
            (ProductId(5), "Leaf", "Nissan", 28_140, 8, Saleh),
            (ProductId(6), "Ariya", "Nissan", 39_770, 8, Saleh),
            (ProductId(7), "EQS 450+", "Benz", 104_400, 9, Zahra),
            (ProductId(8), "EQE 350", "Benz", 74_900, 9, Zahra),
            (ProductId(10), "i4 eDrive40", "BMW", 59_400, 10, Yas)
        })
        {
            yield return Row(daysAgo, "10:00", by, AuditAction.Created, AuditItemType.Product, id, name,
                             [C("Name", null, name), C("Category", null, category), C("Price", null, price.ToString(CultureInfo.InvariantCulture))],
                             by == Yas ? YasPc : "Chrome on Windows", by == Yas ? YasPcIp : by == Zahra ? ZahraIp : by == Mina ? MinaIp : SalehIp);
        }
        //#endif
    }
}
