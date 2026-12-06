using System.Security.Cryptography;
using System.Text;

namespace Bit.Fabric.Workbench.Components.Pages.Boards.Pr353Changes;

/// <summary>What kind of change it is, for its chip.</summary>
public enum Pr353Tag { Security, Bug, Api, Support, Look, Seo, NewProject, Agents }

/// <summary>
/// A file of bit Boilerplate changed on bitfoundation/bitfabric#353, and the line of the change on the pull request's own side,
/// as a link that opens the pull request's changes at it: GitHub names a file's diff by the SHA-256 of its path.
/// </summary>
public sealed record Pr353File(string Path, int? Line = null, bool IsTest = false)
{
    private const string Root = "src/Boilerplate/Bit.Boilerplate/";

    public string Name => System.IO.Path.GetFileName(Path);

    public string Url => $"https://github.com/bitfoundation/bitfabric/pull/353/changes#diff-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Root + Path)))}{(Line is null ? "" : $"R{Line}")}";
}

/// <summary>
/// One change in behavior, with a label of a word or two for its jump chip: who meets it, a scenario, what happened before and what happens now, an example in code, and its
/// files. <see cref="InFabric"/> says bit Fabric got the same change.
/// </summary>
public sealed record Pr353Change(string Id, string Short, Pr353Tag Tag, string Icon, string Title, string Who, string Scenario,
    string Before, string After, string? Example, Pr353File[] Files, bool InFabric, string? Note = null);

/// <summary>A file whose only change is a comment or a pointer, with what its comment says now.</summary>
public sealed record Pr353Quiet(Pr353File File, string What);

/// <summary>
/// bit Boilerplate's changes on bitfoundation/bitfabric#353 outside its .docs and its Workbench (the boards and their
/// tests), read on the branch yasmoradi/352/docs-boards at f894256e on 6 December 2026. Line numbers are that commit's.
/// </summary>
public static class Pr353ChangesFacts
{
    public const string ReadOn = "خوانده‌شده در ۶ دسامبر ۲۰۲۶";

    /// <summary>The commit of typos and tidy-ups that change no behavior: the passwordless resource keys, Clean.sh in the solution files and the rest.</summary>
    public const string TidyCommitUrl = "https://github.com/bitfoundation/bitfabric/pull/353/commits/f894256e89b52133035d9a4564005b203231015e";

    public static readonly Pr353Change[] Changes =
    [
        new("trusted", "کدِ ورود", Pr353Tag.Security, BitIconName.Shield,
            "کد ورود فقط به دستگاه‌های مطمئن می‌رود",
            "هر حسابی که ورود دومرحله‌ای دارد",
            "سارا ورود دومرحله‌ای را روشن کرده، ولی لپ‌تاپ اداره هنوز نشستِ قدیمی‌اش را دارد.",
            "کسی پشت آن لپ‌تاپ ایمیل سارا را در صفحه‌ی ورود می‌زد و کدِ ورود روی همان لپ‌تاپ هم می‌آمد.",
            "کد فقط به نشستی می‌رسد که مرحله‌ی دوم را گذرانده، همان‌جا که کدِ دومرحله‌ای می‌رود.",
            "SendOtp → push & SignalR → only UserSession.Trusted",
            [
                new("src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.cs", 551),
                new("src/Tests/Features/Identity/TrustedSessionTests.cs", 227, IsTest: true)
            ],
            InFabric: true),

        new("windows-version", "نسخه‌ی Windows", Pr353Tag.Bug, BitIconName.WindowsLogo,
            "اپِ Windows با نسخه‌ی واقعی‌اش بسته‌بندی می‌شود",
            "هر کسی که اپِ Windows را منتشر یا به‌روز می‌کند",
            "تیم نسخه‌ی 1.0.15 اپ را منتشر می‌کند و کاربری که 1.0.14 دارد آن را نصب می‌کند.",
            "هر build، با هر Version، به نامِ 1.0.0.0 بسته‌بندی می‌شد؛ Windows آن را روی نسخه‌ی قبلی نصب نمی‌کرد و بررسیِ force update هم همیشه 1.0.0.0 می‌دید.",
            "بسته 1.0.15.0 است: روی نسخه‌ی قبلی نصب می‌شود و هدرِ X-App-Version نسخه‌ی واقعی را می‌فرستد.",
            "Version 1.0.15  →  MSIX 1.0.15.0  (was 1.0.0.0)",
            [
                new("src/Client/Boilerplate.Client.Maui/Boilerplate.Client.Maui.csproj", 66),
                new("src/Client/Boilerplate.Client.Maui/Platforms/Windows/Package.appxmanifest", 13),
                new("src/Tests/Features/TemplateConfig/HybridHostHardeningTests.cs", 200, IsTest: true)
            ],
            InFabric: true,
            Note: "versionCode اندروید و بررسیِ بازه‌اش برای Google Play همان است که بود."),

        new("try-again", "زمانِ صبر", Pr353Tag.Bug, BitIconName.Timer,
            "«دوباره امتحان کن» زمانِ درست را می‌گوید",
            "اپ یا API‌ای که از روی جواب شمارش معکوس می‌سازد",
            "کاربر کدِ ورود خواسته و ۳۰ ثانیه بعد «ارسال دوباره» را می‌زند؛ عمرِ کد ۲ دقیقه است.",
            "جوابِ 429 زمانِ ماندهِ منفی می‌داد، پس شمارش معکوس از همان اول تمام بود.",
            "همان یک دقیقه و نیمی را می‌دهد که واقعاً مانده.",
            "429 · TryAgainIn: -00:01:30  →  00:01:30",
            [
                new("src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.cs", 521),
                new("src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.EmailConfirmation.cs", 71),
                new("src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.PhoneConfirmation.cs", 67),
                new("src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.ResetPassword.cs", 28),
                new("src/Tests/Features/Identity/OneTimeTokenTests.cs", 144, IsTest: true)
            ],
            InFabric: true,
            Note: "کدِ ایمیل، پیامک، بازیابیِ رمز، کدِ دومرحله‌ای و پیامِ قفل‌شدنِ حساب، همه."),

        new("top", "سقفِ $top", Pr353Tag.Api, BitIconName.BulletedList,
            "لیست‌ها $top بیش از ۱۰۰ را رد می‌کنند",
            "هر کسی که API لیست‌ها را صدا می‌زند",
            "برنامه‌ای ۵۰۰۰ محصول را در یک درخواست می‌خواهد.",
            "پنج لیستی که خودشان صفحه‌بندی می‌کنند هر عددی را می‌پذیرفتند؛ بقیه بالای ۱۰۰ را رد می‌کردند.",
            "همه یک‌جورند: 400. بدونِ $top هنوز همه‌ی ردیف‌ها می‌آید، برای خروجیِ Excel.",
            "GET /api/v1/Product/GetProducts?$top=5000  →  400",
            [
                new("src/Server/Boilerplate.Server.Api/Infrastructure/Extensions/IQueryableExtensions.cs", 21),
                new("src/Server/Boilerplate.Server.Api/Features/Products/ProductController.cs", 39),
                new("src/Server/Boilerplate.Server.Api/Features/Categories/CategoryController.cs", 29),
                new("src/Server/Boilerplate.Server.Api/Features/Todo/TodoItemController.cs", 30),
                new("src/Server/Boilerplate.Server.Api/Features/Tenants/TenantManagementController.cs", 34),
                new("src/Tests/Features/Tenants/TenantManagementQueryTests.cs", 19, IsTest: true)
            ],
            InFabric: true),

        new("notification-click", "کلیک روی اعلان", Pr353Tag.Bug, BitIconName.Ringer,
            "کلیک روی اعلانِ پیام، صفحه‌اش را باز می‌کند",
            "کاربرانِ مرورگرِ دسکتاپ",
            "ادمین در صفحه‌ی Roles برای نقشِ «فروش» پیامی با لینکِ یک صفحه می‌فرستد.",
            "اعلان روی دسکتاپ می‌آمد، ولی کلیک رویش کاری نمی‌کرد.",
            "کلیک، اپ را به همان صفحه می‌برد. جلو آمدنِ تب منتظرِ رفعِ باگِ Butil است.",
            "SHOW_MESSAGE { pageUrl: \"/terms\" }  →  click  →  /terms",
            [
                new("src/Client/Boilerplate.Client.Core/Components/AppClientCoordinator.cs", 319),
                new("src/Client/Boilerplate.Client.Web/wwwroot/service-worker.js", 28),
                new("src/Client/Boilerplate.Client.Web/wwwroot/service-worker.published.js", 26),
                new("src/Tests/Features/SignalR/ShowMessageNotificationUITests.cs", 21, IsTest: true)
            ],
            InFabric: true,
            Note: "Service Worker هم حالا در پروژه‌ی بی‌push کلیک را می‌گیرد، مثلِ Chrome اندروید."),

        new("support-panel", "پنلِ Support", Pr353Tag.Support, BitIconName.Headset,
            "پشتیبانی می‌بیند پیش از باز شدنِ BevTools چه شد",
            "پشتیبانی، روی Test و Development",
            "کاربری روی Test می‌گوید ذخیره‌ی محصول خطا داد؛ پشتیبانی می‌گوید BevTools را باز کن.",
            "BevTools بعداً بازشده در مرورگر پنلِ Support نداشت و خطِ زمانیِ جلسه ضبط نمی‌شد.",
            "پنلِ Support هست: خطِ زمانیِ پیش از باز شدن، گروهِ خطاها و یک support bundle.",
            "Diagnostics.Enabled = Development || (Browser && !Production)",
            [
                new("src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/IClientCoreServiceCollectionExtensions.cs", 48),
                new("src/Client/Boilerplate.Client.Core/Components/Layout/Diagnostic/AppBevTools.cs", 30),
                new("src/Tests/Features/Diagnostics/AppBevToolsTests.cs", 16, IsTest: true)
            ],
            InFabric: true,
            Note: "در Production مرورگر این خطِ زمانی را نگه نمی‌دارد، تا هزینه‌ای نداشته باشد."),

        new("code-font", "فونتِ کد", Pr353Tag.Look, BitIconName.Code,
            "کد در صفحه‌ی فارسی monospace می‌ماند",
            "هر صفحه‌ای به فارسی",
            "جمله‌ای با عددِ لاتین در صفحه‌ی فارسی، تکه‌ای کد مثلِ dotnet run دارد.",
            "هر چه داخلِ .app-latin-digits بود فونتِ متن را می‌گرفت، کد هم.",
            "فونتِ متن فقط به ارث می‌رسد؛ کد فونتِ monospace خودش را نگه می‌دارد.",
            ":lang(fa) .app-latin-digits *  →  --bit-tpg-font-family",
            [
                new("src/Client/Boilerplate.Client.Core/Styles/_rtl-fonts.scss", 37)
            ],
            InFabric: true),

        new("noindex", "sitemap", Pr353Tag.Seo, BitIconName.SiteScan,
            "صفحه‌ای که نباید در جستجو بیاید، با یک attribute از sitemap بیرون می‌ماند",
            "کسی که به Landing page صفحه اضافه می‌کند",
            "توسعه‌دهنده صفحه‌ی «لغوِ اشتراکِ خبرنامه» را می‌سازد که موتورِ جستجو نباید فهرستش کند.",
            "sitemap فقط مسیرهای /waitlist/ و صفحه‌ی not-found را کنار می‌گذاشت؛ صفحه‌ی تازه‌ای که noindex بود سر از sitemap درمی‌آورد.",
            "صفحه با [NoIndex] علامت می‌خورد و sitemap کنارش می‌گذارد؛ تستی شکست می‌خورد اگر تگِ robots و این علامت با هم نخوانند.",
            "@attribute [NoIndex]  →  not in sitemap.xml",
            [
                new("src/LandingPage/Boilerplate.LandingPage.Server/Features/Seo/SeoEndpoints.cs", 15),
                new("src/LandingPage/Boilerplate.LandingPage.Client/Infrastructure/NoIndexAttribute.cs", 8),
                new("src/LandingPage/Boilerplate.LandingPage.Tests/Features/PageTests.cs", 152, IsTest: true)
            ],
            InFabric: false,
            Note: "sitemap صفحه‌های امروز همان است؛ bit Fabric صفحه‌ی Landing ندارد."),

        new("new-project", "bit new", Pr353Tag.NewProject, BitIconName.Add,
            "پروژه‌ی تازه تست‌های پیشرفته را نمی‌گیرد",
            "هر bit new بدونِ advancedTests",
            "کسی با bit new پروژه می‌سازد و تست‌های پیشرفته را نمی‌خواهد.",
            "ScopedStylesTests که با #337 آمده بود، باز هم در پروژه‌اش بود.",
            "آن و سه تستِ تازه‌ی همین PR فقط با advancedTests می‌آیند.",
            "advancedTests != true  →  exclude",
            [
                new(".template.config/template.json", 949)
            ],
            InFabric: false),

        new("deploy-skill", "دستورِ deploy", Pr353Tag.Agents, BitIconName.Robot,
            "دستورِ deploy خودِ کار را می‌گوید",
            "agentی که اپ را منتشر می‌کند",
            "agent دارد push را برای iOS راه می‌اندازد.",
            "دستور می‌گفت برو board پیام‌ها را ببین؛ agent در Workbench نمی‌گردد.",
            "همان‌جا می‌گوید کلیدِ APNs را در Apple بساز، .p8 فقط یک بار دانلود می‌شود و bit pipeline نگهش می‌دارد.",
            null,
            [
                new(".github/agents/deploy.agent.md", 326),
                new(".github/agents/ai-dlc.agent.md", 76),
                new(".github/agents/troubleshoot.agent.md", 96)
            ],
            InFabric: false,
            Note: "همین‌طور Sign in with Apple، امضای اپ‌ها، طرزِ ثبتِ health check و پاک کردنِ cache."),
    ];

    public static readonly Pr353Quiet[] FixedComments =
    [
        new(new("src/Server/Boilerplate.Server.Api/Infrastructure/SignalR/AppHub.cs", 9), "Clients.User تبی را که بعداً وارد شده جا می‌اندازد"),
        new(new("src/Server/Boilerplate.Server.Api/Features/Diagnostic/ServerDiagnosticService.cs", 39), "کدام هدرها در گزارش پوشانده می‌شوند"),
        new(new("src/Shared/Features/Diagnostic/DeploymentConfigurationDto.cs", 67), "Hangfire جدا یک فایلِ SQLite در App_Data است"),
        new(new("src/Client/Boilerplate.Client.Core/Components/Pages/Settings/Account/PasswordlessTab.razor.cs", 41), "نمونه‌ی کامنت‌شده از IWebAuthnService می‌پرسد"),
        new(new("Bit.ResxTranslator.json", 18), "کلید را null بگذار و در متغیرِ محیطیِ OpenAI__ApiKey بده"),
        new(new(".gemini/commands/review.toml", 8), "بی‌آرگومان، شاخه را با origin/main مقایسه می‌کند"),
        new(new(".gemini/commands/ai-dlc.toml", 1), "Test فقط به درخواست، و CI پیش از هر انتشار"),
        new(new(".claude/skills/ai-dlc/SKILL.md", 3), "همان توضیحِ خودِ skill، و همین‌طور workbench و localize-strings"),
    ];

    public static readonly Pr353File[] Pointers =
    [
        new("src/Client/Boilerplate.Client.Core/Components/Pages/TodoPage.razor.cs", 9),
        new("src/Client/Boilerplate.Client.Core/Components/Pages/OfflineTodoPage.razor.cs", 10),
        new("src/Client/Boilerplate.Client.Core/tsconfig.json", 5),
        new("src/Server/Boilerplate.Server.Api/Program.Services.cs", 622),
        new("src/Server/Boilerplate.Server.Api/appsettings.json", 169),
        new("src/Server/Boilerplate.Server.Api/Features/Products/ProductEmbeddingService.cs", 64),
        new("src/Server/Boilerplate.Server.Api/Infrastructure/Services/AppleP8Key.cs", 9),
        new("src/Server/Boilerplate.Server.AppHost/Program.cs", 200),
        new("src/Server/Boilerplate.Server.AppHost/Infrastructure/Realms/README.md", 35),
        new(".github/workflows/cd-template.yml", 108),
        new(".github/agents/template-diff.agent.md", 59),
        new(".github/agents/write-tests.agent.md", 9),
        new(".github/agents/boards.agent.md", 37),
        new("specs/workarounds.md", 30),
        new("src/Tests/Features/Diagnostics/ApplicationInsightsTests.cs", 13, IsTest: true),
        new("src/Tests/Features/Diagnostics/TelemetrySamplingTests.cs", 9, IsTest: true),
        new("src/Tests/Features/ServerWeb/BrowserTelemetryTests.cs", 11, IsTest: true),
        new("src/Tests/Features/TemplateConfig/TemplateConfigurationTests.cs", 215, IsTest: true),
        new("src/Tests/Features/Urls/ODataQueryFilterTests.cs", 8, IsTest: true),
    ];
}
