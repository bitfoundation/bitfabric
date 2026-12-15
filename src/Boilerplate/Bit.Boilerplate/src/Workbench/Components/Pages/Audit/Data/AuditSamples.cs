namespace Boilerplate.Workbench.Components.Pages.Audit.Data;

/// <summary>
/// The activity log's sample rows and the catalog they are about, the same on every run of a day: the times count back from
/// today, so "Today" and "Yesterday" stay true. The signed-in user of the Workbench is Yas, whose rows are "your activity".
/// </summary>
public static class AuditSamples
{
    public static readonly AuditActor Yas = new("Yas", "yas@bitfabric.co");
    public static readonly AuditActor Saleh = new("Saleh", "saleh@bitfabric.co");
    public static readonly AuditActor Zahra = new("Zahra", "zahra@bitfabric.co");
    public static readonly AuditActor Mina = new("Mina", "mina@bitfabric.co");

    private const string YasPc = "Chrome on Windows";
    private const string YasPhone = "Safari on iPhone";
    private const string YasPcIp = "85.12.40.17";
    private const string YasPhoneIp = "31.56.210.4";

    public static readonly AuditProduct[] Products =
    [
        new("p-model3", "Model 3", "Tesla", 39_990),
        new("p-modely", "Model Y", "Tesla", 44_990),
        new("p-mache", "Mustang Mach-E", "Ford", 39_995),
        new("p-f150", "F-150 Lightning", "Ford", 54_995),
        new("p-leaf", "Leaf", "Nissan", 27_800),
        new("p-ariya", "Ariya", "Nissan", 39_770),
        new("p-eqs", "EQS 450+", "Benz", 99_900),
        new("p-eqe", "EQE 350", "Benz", 74_900),
        new("p-ix", "iX xDrive50", "BMW", 87_250),
        new("p-i4", "i4 eDrive40", "BMW", 57_900)
    ];

    private static AuditEntry[]? entries;
    private static DateOnly entriesDay;

    /// <summary>Every row, newest first.</summary>
    public static AuditEntry[] All
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Now);

            if (entries is null || entriesDay != today)
            {
                entries = [.. Build(today).OrderByDescending(e => e.At).Select((e, i) => e with { Id = i + 1 })];
                entriesDay = today;
            }

            return entries;
        }
    }

    public static string Price(decimal price) => $"${price.ToString("N0", CultureInfo.InvariantCulture)}";

    private static IEnumerable<AuditEntry> Build(DateOnly today)
    {
        var offset = DateTimeOffset.Now.Offset;

        AuditEntry Entry(int daysAgo, string time, AuditActor actor, AuditAction action, AuditItemKind kind, string? itemId, string title,
                         AuditChange[] changes, string device, string ip, AuditActor? about = null, bool alerted = false)
        {
            var at = today.AddDays(-daysAgo).ToDateTime(TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture));
            return new(0, new DateTimeOffset(at, offset), actor, action, kind, itemId, title, changes, device, ip, about ?? (kind is AuditItemKind.Account ? actor : null), alerted);
        }

        AuditChange C(string field, string? before, string? after) => new(field, before, after);

        // Today
        yield return Entry(0, "14:52", Yas, AuditAction.Updated, AuditItemKind.Product, "p-model3", "Model 3", [C("Price", Price(42_990), Price(39_990))], YasPc, YasPcIp);
        yield return Entry(0, "14:31", Saleh, AuditAction.Created, AuditItemKind.Product, "p-ix", "iX xDrive50", [C("Name", null, "iX xDrive50"), C("Category", null, "BMW"), C("Price", null, Price(87_250))], "Safari on iPhone", "94.182.33.90");
        yield return Entry(0, "13:05", Zahra, AuditAction.Updated, AuditItemKind.Product, "p-leaf", "Leaf", [C("Description", "Nissan's first electric hatchback.", "Nissan's electric hatchback, now with a 62 kWh battery."), C("Picture", "leaf-2024.webp", "leaf-2026.webp")], "Edge on Windows", "5.160.71.22");
        yield return Entry(0, "11:48", Yas, AuditAction.SignedIn, AuditItemKind.Account, null, Yas.Email, [C("Method", null, "Passkey")], YasPc, YasPcIp);
        yield return Entry(0, "10:20", Mina, AuditAction.Deleted, AuditItemKind.Product, "p-mustang19", "Mustang Mach 1 (2019)", [C("Name", "Mustang Mach 1 (2019)", null), C("Category", "Ford", null), C("Price", Price(52_400), null)], "Firefox on Mac", "2.144.18.203");
        yield return Entry(0, "09:12", Saleh, AuditAction.Updated, AuditItemKind.Category, "c-tesla", "Tesla", [C("Color", "#E31937", "#CC0000")], "Safari on iPhone", "94.182.33.90");
        yield return Entry(0, "09:58", Saleh, AuditAction.SessionRevoked, AuditItemKind.User, "u-yas", Yas.Name, [C("Session", "Firefox on Android", null)], "Safari on iPhone", "94.182.33.90", about: Yas);
        yield return Entry(0, "03:12", AuditActor.Someone, AuditAction.SignInFailed, AuditItemKind.Account, null, Yas.Email, [C("Reason", null, "Wrong password")], "Firefox on Linux", "45.95.147.231", about: Yas);

        // Yesterday
        yield return Entry(1, "18:40", Yas, AuditAction.Updated, AuditItemKind.UserGroup, "g-premium", "premium", [C("Max privileged sessions", "3", "5")], YasPc, YasPcIp);
        yield return Entry(1, "17:02", Yas, AuditAction.FeatureGranted, AuditItemKind.UserGroup, "g-early", "early-adopters", [C("Features", null, "Customize the dashboard")], YasPc, YasPcIp);
        yield return Entry(1, "16:15", Zahra, AuditAction.Updated, AuditItemKind.Product, "p-model3", "Model 3", [C("Name", "Model 3 LR", "Model 3")], "Edge on Windows", "5.160.71.22");
        yield return Entry(1, "15:30", Saleh, AuditAction.Updated, AuditItemKind.Product, "p-model3", "Model 3 LR", [C("Price", Price(44_990), Price(42_990))], "Chrome on Windows", "94.182.33.90");
        yield return Entry(1, "12:00", Yas, AuditAction.PasswordChanged, AuditItemKind.Account, null, Yas.Email, [], YasPhone, YasPhoneIp);
        yield return Entry(1, "21:05", Yas, AuditAction.SignedIn, AuditItemKind.Account, null, Yas.Email, [C("Method", null, "Password")], "Chrome on Android", "5.120.9.44", alerted: true);
        yield return Entry(1, "09:45", Mina, AuditAction.Created, AuditItemKind.Category, "c-rivian", "Rivian", [C("Name", null, "Rivian"), C("Color", null, "#F5A623")], "Firefox on Mac", "2.144.18.203");

        // Two days ago
        yield return Entry(2, "19:10", Yas, AuditAction.TwoFactorEnabled, AuditItemKind.Account, null, Yas.Email, [C("Two-factor sign-in", "Off", "On")], YasPhone, YasPhoneIp);
        yield return Entry(2, "16:44", Saleh, AuditAction.Created, AuditItemKind.Product, "p-model3", "Model 3 LR", [C("Name", null, "Model 3 LR"), C("Category", null, "Tesla"), C("Price", null, Price(44_990))], "Chrome on Windows", "94.182.33.90");
        yield return Entry(2, "16:45", AuditActor.System, AuditAction.Updated, AuditItemKind.Product, "p-model3", "Model 3 LR", [C("Picture's alt text", null, "Red Tesla Model 3 sedan, front three-quarter view")], "AI picture check", "");
        yield return Entry(2, "14:02", Yas, AuditAction.Deleted, AuditItemKind.User, "u-omid", "test.user@example.com", [C("Email", "test.user@example.com", null)], YasPc, YasPcIp);
        yield return Entry(2, "13:20", Yas, AuditAction.SessionRevoked, AuditItemKind.User, "u-saleh", "Saleh", [C("Session", "Firefox on Android", null)], YasPc, YasPcIp);
        yield return Entry(2, "11:30", Zahra, AuditAction.PersonalDataExported, AuditItemKind.User, "u-yas", Yas.Name, [], "Edge on Windows", "5.160.71.22", about: Yas);
        yield return Entry(2, "10:05", Zahra, AuditAction.Updated, AuditItemKind.Product, "p-eqs", "EQS 450+", [C("Price", Price(104_400), Price(99_900))], "Edge on Windows", "5.160.71.22");

        // Three days ago
        yield return Entry(3, "20:31", Yas, AuditAction.SignedIn, AuditItemKind.Account, null, Yas.Email, [C("Method", null, "Email code")], YasPhone, YasPhoneIp);
        yield return Entry(3, "15:12", Saleh, AuditAction.Updated, AuditItemKind.Product, "p-leaf", "Leaf", [C("Price", Price(28_140), Price(27_800))], "Chrome on Windows", "94.182.33.90");
        yield return Entry(3, "10:40", Saleh, AuditAction.MemberAdded, AuditItemKind.UserGroup, "g-premium", "premium", [C("Members", null, Yas.Email)], "Chrome on Windows", "94.182.33.90", about: Yas);
        yield return Entry(3, "11:00", Mina, AuditAction.MemberAdded, AuditItemKind.UserGroup, "g-early", "early-adopters", [C("Members", null, "zahra@bitfabric.co")], "Firefox on Mac", "2.144.18.203");
        yield return Entry(3, "09:30", Yas, AuditAction.Updated, AuditItemKind.Product, "p-i4", "i4 eDrive40", [C("Price", Price(59_400), Price(57_900)), C("Description", "BMW's electric Gran Coupé.", "BMW's electric Gran Coupé, 510 km of range.")], YasPc, YasPcIp);

        // Older: when each product of the catalog was added, so every one has a history.
        var created = new (string Id, string Name, string Category, decimal Price, int DaysAgo, AuditActor Actor)[]
        {
            ("p-modely", "Model Y", "Tesla", 44_990, 5, Saleh),
            ("p-mache", "Mustang Mach-E", "Ford", 41_995, 6, Mina),
            ("p-f150", "F-150 Lightning", "Ford", 54_995, 6, Mina),
            ("p-leaf", "Leaf", "Nissan", 28_140, 8, Saleh),
            ("p-ariya", "Ariya", "Nissan", 39_770, 8, Saleh),
            ("p-eqs", "EQS 450+", "Benz", 104_400, 9, Zahra),
            ("p-eqe", "EQE 350", "Benz", 74_900, 9, Zahra),
            ("p-i4", "i4 eDrive40", "BMW", 59_400, 10, Yas)
        };

        foreach (var p in created)
        {
            yield return Entry(p.DaysAgo, "10:00", p.Actor, AuditAction.Created, AuditItemKind.Product, p.Id, p.Name,
                               [C("Name", null, p.Name), C("Category", null, p.Category), C("Price", null, Price(p.Price))],
                               p.Actor == Yas ? YasPc : "Chrome on Windows", p.Actor == Yas ? YasPcIp : "94.182.33.90");
        }

        yield return Entry(5, "12:30", Yas, AuditAction.SignedIn, AuditItemKind.Account, null, Yas.Email, [C("Method", null, "Password")], YasPc, YasPcIp);
        yield return Entry(5, "09:15", Mina, AuditAction.Updated, AuditItemKind.Product, "p-mache", "Mustang Mach-E", [C("Price", Price(41_995), Price(39_995))], "Firefox on Mac", "2.144.18.203");
        yield return Entry(7, "17:20", Yas, AuditAction.Updated, AuditItemKind.Category, "c-benz", "Benz", [C("Name", "Mercedes", "Benz")], YasPc, YasPcIp);
        yield return Entry(9, "08:05", Yas, AuditAction.SignedIn, AuditItemKind.Account, null, Yas.Email, [C("Method", null, "Passkey")], YasPc, YasPcIp);
    }
}

/// <summary>
/// The activity log's api stand-in for a page: every read goes through the scenario state, so the Loading, Empty, Error
/// and Slow switches reach the page the way they will reach the app's.
/// </summary>
public sealed class AuditSampleService(WorkbenchScenarioState scenarioState)
{
    /// <summary>What the signed-in user did, and what was done to their account, newest first.</summary>
    public Task<AuditEntry[]> GetMine(CancellationToken cancellationToken) =>
        scenarioState.Load("audit.mine", () => AuditSamples.All.Where(e => e.Actor == AuditSamples.Yas || e.About == AuditSamples.Yas).ToArray(), () => [], cancellationToken);

    /// <summary>The rows of the tenant the user is signed into.</summary>
    public Task<AuditEntry[]> GetLog(CancellationToken cancellationToken) =>
        scenarioState.Load("audit.log", () => AuditSamples.All, () => [], cancellationToken);

    /// <summary>One item's rows, newest first.</summary>
    public Task<AuditEntry[]> GetItemHistory(AuditItemKind kind, string itemId, CancellationToken cancellationToken) =>
        scenarioState.Load($"audit.item.{itemId}", () => AuditSamples.All.Where(e => e.Kind == kind && e.ItemId == itemId).ToArray(), () => [], cancellationToken);

    public Task<AuditProduct[]> GetProducts(CancellationToken cancellationToken) =>
        scenarioState.Load("audit.products", () => AuditSamples.Products, () => [], cancellationToken);
}
