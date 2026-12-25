//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.AuditLog;

/// <summary>One part of a row of the activity log: what it answers, and the sample's value.</summary>
public sealed record AuditRowPart(string Question, string Value, string? Note = null);

/// <summary>One of the three places the activity log shows in: who looks, what they see, where, and the feature it needs.</summary>
public sealed record AuditPlace(string IconName, string Who, string What, string Where, string Feature, bool IsFeature);

/// <summary>A scope of a feature's name and what it reaches, without and with multitenancy.</summary>
public sealed record AuditScope(string Example, string SingleTenant, string MultiTenant);

/// <summary>A feature of the code against the Resource_Action_Scope rule; <paramref name="Was"/> is its name before it was fixed.</summary>
public sealed record AuditName(string Name, string? Was = null, string? Note = null);

/// <summary>A column of the AuditEntries table.</summary>
public sealed record AuditColumn(string Name, string Type, string Note);

/// <summary>
/// The board's content, in Persian: how the activity log is designed, before it is built. The samples match the Workbench
/// pages it shows (Components/Pages/AppPages/Audit).
/// </summary>
public static class AuditLogFacts
{
    public static readonly AuditRowPart[] RowParts =
    [
        new("کِی", "14:52", "امروز"),
        new("چه کسی", "Yas"),
        new("چه کاری", "Changed"),
        new("روی چه", "Product · Stoneware cup set"),
        new("چه تغییری", "Price: $54 → $48", "هر فیلد، قبل و بعد"),
        new("از کجا", "Chrome on Windows · 85.12.40.17", "دستگاه و IP")
    ];

    public static readonly AuditPlace[] Places =
    [
        new(BitIconName.Contact, "کاربر", "کارهای خودش، و کارِ دیگران روی حسابش", "Settings › Activity", "بدون Feature", false),
        new(BitIconName.People, "ادمین", "کارهای همه در tenant جاری", "Management › Activity log", "Audit_View", true),
        new(BitIconName.Product, "روی ردیف محصول", "تاریخچه‌ی همان ردیف", "Products › دکمه‌ی History", "Audit_View", true)
    ];

    public static readonly AuditScope[] Scopes =
    [
        new("Todo_Manage_Self", "فقط مال خودش", "فقط مال خودش"),
        new("Todo_Manage", "همه", "همه‌ی tenant جاری؛ برای Global admin هم"),
        new("Todo_Manage_Global", "—", "فقط وقتی صفحه‌ای همه‌ی tenantها را با هم نشان دهد")
    ];

    public const string ScopeNote = "امروز دو صفحه این‌طورند: All tenants با Tenant_Manage_Global، و Users با Users_Manage_Global. صفحه‌ی Products، و Activity log هم، حتی به Global admin فقط tenant جاری را نشان می‌دهند و برای tenant دیگر باید سوئیچ کرد.";

    public static readonly AuditName[] Names =
    [
        new("DevTools_Use", "DevMcp", "Action نداشت"),
        new("PersonalData_Export", "Users_PersonalData_Export", "PersonalData جای Action خوانده می‌شد"),
        new("Tenant_Manage_Global", "Tenants_Manage_Global", "جمع بود، Tenant_Manage مفرد"),
        new("Users_Manage_Global", null, "تازه: صفحه‌ی Users که کاربرانِ همه‌ی tenantها را با هم نشان می‌دهد"),
        new("Roles_Manage"),
        new("Users_View"),
        new("Users_Manage"),
        new("Tenant_Manage"),
        new("Tenant_Invite"),
        new("Notifications_Send"),
        new("SystemPrompts_Write"),
        new("Jobs_Manage"),
        new("OAuthClients_Manage"),
        new("Operations_View"),
        new("Dashboard_View"),
        new("Dashboard_Customize"),
        new("ProductCatalog_View"),
        new("ProductCatalog_Manage"),
        new("Todo_Manage_Self")
    ];

    public static readonly string[] AlertFacts =
    [
        "کِی: ورودِ موفق از IPای که در ورودهای یک سالِ گذشته‌ی کاربر نبوده. اولین ورود بعد از ثبت‌نام هشدار ندارد.",
        "به کجا: هر ایمیل و شماره‌ی تأییدشده‌ی کاربر، از همان راهی که کدِ ورود می‌رود، و push به sessionهای مطمئنِ دیگرش.",
        "سابقه‌ی IPها همین ردیف‌های ورود است؛ جدولِ تازه‌ای نمی‌خواهد."
    ];

    public const string AlertSubject = "New sign-in to your account";

    public const string AlertBody = "Hi Yas, someone signed into your account from an IP address you haven't used before: Chrome on Android, 5.120.9.44, yesterday at 21:05. If it was you, there's nothing to do. If it wasn't, end that session and change your password.";

    public const string AlertButton = "Review your sessions";

    public const string AlertSms = "New sign-in to your account from Chrome on Android (5.120.9.44). Not you? Review your sessions: app.example.com/settings/sessions";

    public static readonly string[] GdprFacts =
    [
        "هر Export اطلاعات شخصی یک ردیف است: چه کسی، اطلاعاتِ چه کسی را، کِی و از کجا گرفت.",
        "صاحبِ اطلاعات هم آن را در «فعالیت‌های من» می‌بیند: «Zahra exported your personal data».",
        "این سابقه نشان می‌دهد هر درخواستِ دسترسی (ماده‌ی 15) کِی و به دستِ چه کسی جواب گرفت؛ همان پاسخ‌گویی‌ای که بندِ 2 ماده‌ی 5 می‌خواهد."
    ];

    public static readonly AuditColumn[] Columns =
    [
        new("Id", "Guid", "نسخه‌ی 7، پس به ترتیبِ زمان هم مرتب است"),
        new("TenantId", "Guid", "فقط با multitenant؛ همان فیلترِ tenant بقیه‌ی جدول‌ها"),
        new("At", "DateTimeOffset", "کِی"),
        new("UserId", "Guid?", "چه کسی. خالی: خودِ اپ، یا ورودِ ناموفق. بی FK، تا با حذفِ کاربر ردیف بماند"),
        new("Action", "int", "چه کاری: Created، Updated، Deleted، SignedIn، SignInFailed و…"),
        new("ItemType", "string(64)", "Product، Category، Role، User…"),
        new("ItemId", "Guid?", "کدام ردیف؛ بی FK، چون شاید حذف شود"),
        new("ItemTitle", "string(256)", "نامش در همان لحظه"),
        new("AboutUserId", "Guid?", "حسابی که ردیف به آن مربوط است؛ «فعالیت‌های من»ِ او"),
        new("Changes", "JSON", "فهرستِ Field، Before و After؛ jsonb در PostgreSQL، متن در بقیه"),
        new("Device", "string(128)?", "Chrome on Windows"),
        new("Ip", "string(45)?", "IPv4 یا IPv6")
    ];

    public static readonly string[] StorageFacts =
    [
        "کتابخانه‌ی تازه‌ای اضافه نمی‌شود. AppDbContext همین حالا OnSavingChanges دارد و ChangeTracker EF Core قبل و بعدِ هر فیلد را می‌دهد.",
        "Audit.NET همین را با مدل و تنظیمِ خودش می‌دهد؛ Temporal tableها فقط SQL Server دارند و کلِ ردیف را کپی می‌کنند، بی چه کسی و IP.",
        "Entity با IAuditable وارد می‌شود و فیلدِ حساس با [NotAudited] بیرون می‌ماند؛ Version و UpdatedAt خودبه‌خود بیرون‌اند.",
        "ورود، ورودِ ناموفق، تغییر رمز و بستنِ session را IdentityController خودش می‌نویسد.",
        "Indexها: (TenantId, At)، (ItemType, ItemId, At)، (UserId, At)، (AboutUserId, At).",
        "یک job روزانه‌ی Hangfire ردیف‌های قدیمی‌تر از Audit:RetentionDays را با ExecuteDelete پاک می‌کند."
    ];

    public static readonly string[] Decisions =
    [
        "ثبت می‌شود: افزودن، تغییر و حذفِ محصول، دسته، User group و کاربر؛ دادن و گرفتنِ Feature و Quota؛ ورود، ورودِ ناموفق، تغییر رمز، 2FA و بستنِ session؛ و Export اطلاعات شخصی.",
        "Todo ثبت نمی‌شود: یادداشتِ شخصیِ کاربر است.",
        "دیدنِ صفحه‌ها ثبت نمی‌شود؛ فقط Export اطلاعات شخصی.",
        "هر فیلدِ عوض‌شده با قبل و بعدش؛ رمز، توکن و کدها هرگز.",
        "ردیف در همان SaveChanges تغییر ذخیره می‌شود؛ تغییری بی‌ردیف نمی‌ماند.",
        "ورودِ ناموفق فقط برای حسابی که وجود دارد ثبت می‌شود و قفل‌شدنِ حساب تعدادش را محدود می‌کند؛ ایمیلی که حساب ندارد ردیف نمی‌سازد، تا رباتی جدول را پر نکند.",
        "کارِ دیگران روی حسابِ من در «فعالیت‌های من» با نام و زمان می‌آید؛ دستگاه و IP آن ادمین نه.",
        "Activity log فقط tenant جاری را نشان می‌دهد، برای Global admin هم؛ پس Audit_View_Global نداریم.",
        "صفحه‌ی Users کاربرانِ همه‌ی tenantها را با هم نشان می‌دهد، پس Feature خودش را گرفت: Users_Manage_Global. دیدن و مدیریت با هم، مثلِ Tenant_Manage_Global؛ Users_Manage را در بر دارد، حذفِ کاربر با آن کلِ حساب را پاک می‌کند و Export اطلاعات شخصی هم آن را می‌خواهد.",
        "ردیف‌ها عوض یا حذف نمی‌شوند؛ بعد از 365 روز پاک می‌شوند (تنظیمِ Audit:RetentionDays).",
        "تاریخچه‌ی ردیف محصول هم Audit_View می‌خواهد.",
        "کاربرِ حذف‌شده: ردیف‌هایش با نام «کاربر حذف‌شده» می‌مانند و IP و دستگاهش پاک می‌شود.",
        "Export اطلاعات من، فعالیت‌های خودِ کاربر را هم دارد.",
        "گرید صفحه به صفحه از سرور می‌آید؛ جستجو و فیلتر روی سرور."
    ];

    public const string FeaturesCode = """
        public class AppFeatures
        {
            // A feature is named Resource_Action_Scope. The resource is what the action is done on, such as Todo in Todo_Manage_Self.
            // What every signed-in user may do gets no feature, so there is no Todo_View_Self.
            // _Self limits the action to the user's own items: Todo_Manage_Self adds, edits and deletes the user's own to-do items.
            //#if (multitenant == true)
            // No scope reaches every item of the tenant the user is signed into: Todo_Manage, given to a user or a group, would manage that tenant's to-do items.
            // _Global is for a page that shows every tenant's items together: Tenant_Manage_Global's All tenants page and Users_Manage_Global's Users page. Everywhere
            // else even a global admin switches into a tenant to see its items, so a resource gets a _Global feature only once it has such a page.
            // System features act on the whole deployment, which no tenant owns, so they take no scope and tenant admins don't get them.
            //#else
            // No scope reaches every item: Todo_Manage, given to a user or a group, would manage every to-do item.
            //#endif

            public class Management
            {
                public const string Tenant_Manage_Global = "1.4";
                public const string PersonalData_Export = "1.6";
                public const string Users_Manage_Global = "1.9";
                public const string Audit_View = "1.10";
            }

            public class System
            {
                public const string DevTools_Use = "2.2";
            }

            // Tenant admins get every feature but the _Global and the System ones.
            GetGlobalAdminFeatures().Where(f => f.Name.EndsWith("_Global") is false && f.Group != typeof(System))
        }
        """;

    public const string StorageCode = """
        public class AuditEntry : ITenantAware
        {
            public Guid Id { get; set; } = Guid.CreateVersion7();
            public Guid TenantId { get; set; }
            public DateTimeOffset At { get; set; }
            public Guid? UserId { get; set; }
            public AuditAction Action { get; set; }
            public string ItemType { get; set; } = default!;
            public Guid? ItemId { get; set; }
            public string ItemTitle { get; set; } = default!;
            public Guid? AboutUserId { get; set; }
            public List<AuditChange> Changes { get; set; } = [];
            public string? Device { get; set; }
            public string? Ip { get; set; }
        }

        public record AuditChange(string Field, string? Before, string? After);
        """;
}
