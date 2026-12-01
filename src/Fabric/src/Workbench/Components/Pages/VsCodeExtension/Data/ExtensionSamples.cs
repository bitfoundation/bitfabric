namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

/// <summary>A text in the two languages the extension ships first, picked by the view's culture (See ExtensionPart.T).</summary>
public sealed record ExtensionText(string En, string Fa);

/// <summary>
/// One official AI coding extension: its Marketplace id, the vendor, whether it is installed in this VS Code, and the
/// address its own desktop app opens a folder with, when the vendor documents one. The facts and where they were read are
/// in bitfabric-internal's specs/vscode-extension.md.
/// </summary>
public sealed record AiTool(string Key, string Name, string Vendor, string ExtensionId, string Monogram, string BrandColor, bool IsInstalled, ExtensionText? Note = null, AiDesktopLink? Desktop = null);

/// <summary>A desktop app's own address that opens this folder in it, like codex://new?path=….</summary>
public sealed record AiDesktopLink(string AppName, string UrlFormat);

/// <summary>Which group a prompt shows under, by what it is for.</summary>
public enum PromptGroup
{
    Build,
    Look,
    Ship,
    Fix
}

/// <summary>A prompt a user can give their AI, with the template's skill that answers it.</summary>
public sealed record ExtensionPrompt(string Key, PromptGroup Group, string Skill, string IconName, ExtensionText Title, ExtensionText Text);

/// <summary>How a board groups on the extension, the Workbench's own WorkbenchBoardKind.</summary>
public sealed record ExtensionBoard(string Id, WorkbenchBoardKind Kind, ExtensionText Title, ExtensionText Summary, int Version, ExtensionText VersionNote, int DaysAgo, string WorkbenchKey, string IconName);

/// <summary>A page of a Workbench's catalog, with its review status there.</summary>
public sealed record ExtensionPage(string Key, ExtensionText Title, ExtensionPageStatus Status);

public enum ExtensionPageStatus
{
    Draft,
    InReview,
    Approved,
    Built
}

/// <summary>
/// A Workbench running from one of this repository's working trees, as its registration file and its own /api/workbench
/// say: the folder it runs from, its branch, the issue the branch names and its address.
/// </summary>
public sealed record ExtensionWorkbench(string Key, string Folder, string Branch, int Port, bool IsShared, int? Issue, ExtensionText? IssueTitle, ExtensionPage[] Pages)
{
    public string Url => $"http://localhost:{Port}";
}

/// <summary>An agent's task on a Workbench's Progress page.</summary>
public sealed record ExtensionTask(string Id, string WorkbenchKey, ExtensionText Title, ExtensionTaskState State, int Done, int Steps, int Questions);

public enum ExtensionTaskState
{
    Waiting,
    Working,
    Done
}

/// <summary>
/// An app running from one of the repository's working trees, from its Aspire AppHost: the folder and branch it runs from,
/// the app on this computer, its public link for phones and teammates, the Aspire dashboard and the inbox of its emails.
/// </summary>
public sealed record ExtensionRunningApp(string Key, string Folder, string Branch, string WebUrl, string TunnelUrl, string DashboardUrl, string MailUrl);

/// <summary>A bit Boilerplate release with its highlights: a newer one than the project's bit.json, or the project's own.</summary>
public sealed record ExtensionRelease(string Version, ExtensionText[] Highlights, string NotesUrl);

/// <summary>Everything the sidebar shows for the folder open in VS Code.</summary>
public sealed record ExtensionProject(string Name, string TemplateVersion, string Folder, string Branch, AiTool[] Tools, ExtensionPrompt[] Prompts, ExtensionRelease? Release);

/// <summary>What the running Workbenches of the repository and its worktrees have: their pages, boards and tasks.</summary>
public sealed record ExtensionWorkspace(ExtensionWorkbench[] Workbenches, ExtensionBoard[] Boards, ExtensionTask[] Tasks, ExtensionRunningApp[] Apps);

/// <summary>
/// The sample world of the VS Code extension's design: the project "YourApp" in its main clone, with two worktrees of
/// its own, each with a Workbench running, the official AI extensions as their vendors publish them, and the prompts for
/// the template's skills. It comes out the same on every run.
/// </summary>
public static class ExtensionSamples
{
    public const string WorkbenchesSwitch = "workbenches";
    public const string WorkbenchesSeveral = "several";
    public const string WorkbenchesOne = "one";
    public const string WorkbenchesNone = "none";

    public const string CardsSwitch = "cards";
    public const string CardsShown = "shown";
    public const string CardsSome = "some";
    public const string CardsAll = "all";

    public const string ConsentSwitch = "consent";
    public const string ConsentOn = "on";
    public const string ConsentOff = "off";
    public const string ConsentForced = "forced";

    public const string StarSwitch = "star";
    public const string StarNotYet = "not-yet";
    public const string StarStarred = "starred";
    public const string StarNoGitHub = "no-github";
    public const string StarHidden = "hidden";

    public const string UpdateSwitch = "update";
    public const string UpdateAvailable = "available";
    public const string UpdateCurrent = "current";

    public const string AppSwitch = "app";
    public const string AppSeveral = "several";
    public const string AppOne = "one";
    public const string AppStopped = "stopped";

    public const string AiToolsCard = "ai-tools";
    public const string StarCard = "star";

    public static string PromptCard(string key) => $"prompt-{key}";

    public static string UpdateCard(string version) => $"update-{version}";

    public const string Folder = @"D:\src\your-app";

    /// <summary>The cards the "some" switch has hidden already: the AI tools and three prompts.</summary>
    public static readonly string[] SomeHidden = [AiToolsCard, PromptCard("port"), PromptCard("landing"), PromptCard("tests")];

    public static ExtensionProject Project(bool withRelease) => new("YourApp", "11.0.0", Folder, "main", Tools, Prompts, withRelease ? Release : null);

    public static ExtensionWorkspace Workspace(string workbenches, string apps)
    {
        ExtensionWorkbench[] running = workbenches switch
        {
            WorkbenchesNone => [],
            WorkbenchesOne => [Workbenches[0]],
            _ => Workbenches
        };

        var keys = running.Select(workbench => workbench.Key).ToHashSet();

        return new(running,
                   [.. Boards.Where(board => keys.Contains(board.WorkbenchKey))],
                   [.. Tasks.Where(task => keys.Contains(task.WorkbenchKey))],
                   apps switch
                   {
                       AppStopped => [],
                       AppOne => [Apps[0]],
                       _ => Apps
                   });
    }

    public static string DesktopUrl(AiDesktopLink link) => string.Format(CultureInfo.InvariantCulture, link.UrlFormat, Uri.EscapeDataString(Folder));

    /// <summary>
    /// The official extensions, installed ones first on the sidebar. Their brand colors only stand in for each vendor's own
    /// Marketplace icon, which the extension shows.
    /// </summary>
    private static readonly AiTool[] Tools =
    [
        new("claude", "Claude Code", "Anthropic", "anthropic.claude-code", "C", "#d97757", IsInstalled: true),
        new("copilot", "GitHub Copilot", "GitHub", "GitHub.copilot-chat", "G", "#8957e5", IsInstalled: true),
        new("codex", "Codex", "OpenAI", "openai.chatgpt", "O", "#10a37f", IsInstalled: false,
            Desktop: new("ChatGPT", "codex://new?path={0}")),
        new("gemini", "Gemini Code Assist", "Google", "Google.geminicodeassist", "G", "#4285f4", IsInstalled: false),
        new("kiro", "Kiro", "AWS", "kiro.kiro-for-vscode", "K", "#7b61ff", IsInstalled: false,
            Note: new("after Amazon Q", "جانشین Amazon Q")),
        new("cline", "Cline", "Cline", "saoudrizwan.claude-dev", "C", "#5a5a5a", IsInstalled: false),
        new("mistral", "Mistral Vibe", "Mistral AI", "mistralai.mistral-vibe-code", "M", "#fa520f", IsInstalled: false)
    ];

    private static readonly ExtensionPrompt[] Prompts =
    [
        new("feature", PromptGroup.Build, "ai-dlc", BitIconName.Lightbulb,
            new("A new feature", "یک امکان تازه"),
            new("Add a bookings page where customers pick a time slot, with an email reminder a day before.",
                "یک صفحه‌ی رزرو اضافه کن که مشتری‌ها در آن یک بازه‌ی زمانی انتخاب کنند، با یک ایمیل یادآوری یک روز قبل.")),
        new("board", PromptGroup.Build, "boards", BitIconName.ViewDashboard,
            new("Show it on a board", "روی یک تابلو نشانم بده"),
            new("Compare three payment providers for my app side by side, as a board in the Workbench.",
                "سه درگاه پرداخت را برای اپم کنار هم مقایسه کن، روی یک تابلو در Workbench.")),
        new("design", PromptGroup.Build, "workbench", BitIconName.Design,
            new("Design a page first", "اول صفحه را طراحی کن"),
            new("Design an orders page in the Workbench first, so I can review it on a phone and a desktop.",
                "اول یک صفحه‌ی سفارش‌ها را در Workbench طراحی کن تا روی موبایل و دسکتاپ نظر بدهم.")),
        new("port", PromptGroup.Build, "port", BitIconName.Switch,
            new("Bring an old app over", "آوردن یک اپ قدیمی"),
            new("Port my old shop in ./legacy into this project, with the same features.",
                "فروشگاه قدیمی‌ام را که در پوشه‌ی legacy است، با همان امکانات به این پروژه port کن.")),
        new("entity", PromptGroup.Build, "scaffold-entity", BitIconName.Database,
            new("A new kind of data", "یک نوع داده‌ی تازه"),
            new("Add products with a name, a price and stock, with their list and edit pages.",
                "محصول را با نام، قیمت و موجودی اضافه کن، با صفحه‌های فهرست و ویرایشش.")),
        new("rebrand", PromptGroup.Look, "rebrand", BitIconName.Color,
            new("A new look", "ظاهری تازه"),
            new("Give my app a look inspired by grok.com, with my own logo.",
                "به اپم ظاهری با الهام از grok.com و با لوگوی خودم بده.")),
        new("landing", PromptGroup.Look, "landing-page", BitIconName.Megaphone,
            new("A landing page", "یک landing page"),
            new("Make a landing page for my app with a waitlist, and launch it.",
                "برای اپم یک landing page با فهرست انتظار بساز و منتشرش کن.")),
        new("run", PromptGroup.Ship, "run-app", BitIconName.Play,
            new("Run it", "اجرایش کن"),
            new("Run the app, and give me a link I can open on my phone.",
                "اپ را اجرا کن و لینکی بده که روی موبایلم باز کنم.")),
        new("deploy", PromptGroup.Ship, "deploy", BitIconName.Rocket,
            new("Put it online", "آنلاینش کن"),
            new("Deploy it to my server, ssh root@203.0.113.7, on shop.example.com.",
                "آن را روی سرورم deploy کن، ssh root@203.0.113.7، روی shop.example.com.")),
        new("upgrade", PromptGroup.Ship, "template-diff", BitIconName.Sync,
            new("Stay up to date", "به‌روز بمان"),
            new("Upgrade this project to the newest bit Boilerplate, keeping our own changes.",
                "این پروژه را به جدیدترین نسخه‌ی bit Boilerplate ببر و تغییرات خودمان را نگه دار.")),
        new("fix", PromptGroup.Fix, "troubleshoot", BitIconName.Bug,
            new("Something broke", "چیزی خراب شده"),
            new("Checkout fails in Production since this morning. Find out why and fix it.",
                "پرداخت از امروز صبح در Production خطا می‌دهد. علتش را پیدا و درستش کن.")),
        new("tests", PromptGroup.Fix, "write-tests", BitIconName.TestBeaker,
            new("Tests", "تست‌ها"),
            new("Write tests for the bookings page, like a real user would use it, and run them.",
                "برای صفحه‌ی رزرو تست بنویس، همان‌طور که یک کاربر واقعی از آن استفاده می‌کند، و اجرایشان کن."))
    ];

    /// <summary>The release the project is on, whose highlights the bit tab shows when no newer one is out.</summary>
    public static readonly ExtensionRelease Current = new("11.0.0",
    [
        new("Boards in the Workbench, to see options side by side", "تابلوها در Workbench، برای دیدن گزینه‌ها کنار هم"),
        new("Your AI runs the Android app on your phone", "AI شما اپ Android را روی موبایلتان اجرا می‌کند"),
        new("Every worktree gets a Workbench of its own", "هر worktree یک Workbench مخصوص خودش دارد")
    ], "https://github.com/bitfoundation/bitfabric/releases");

    private static readonly ExtensionRelease Release = new("11.0.1",
    [
        new("Passkeys on Android and Windows", "Passkey روی Android و Windows"),
        new("The Workbench keeps every version of a board", "Workbench هر نسخه‌ی یک تابلو را نگه می‌دارد")
    ], "https://github.com/bitfoundation/bitfabric/releases");

    private static readonly ExtensionWorkbench[] Workbenches =
    [
        new("main", "your-app", "main", 6030, IsShared: true, Issue: null, IssueTitle: null,
        [
            new("theme", new("Theme and components", "تم و کامپوننت‌ها"), ExtensionPageStatus.Built),
            new("orders", new("Orders", "سفارش‌ها"), ExtensionPageStatus.InReview),
            new("product-edit", new("Edit a product", "ویرایش محصول"), ExtensionPageStatus.Approved),
            new("settings", new("Settings", "تنظیمات"), ExtensionPageStatus.Built),
            new("checkout", new("Checkout", "پرداخت"), ExtensionPageStatus.Draft)
        ]),
        new("bookings", "bookings", "alex/42/bookings", 6031, IsShared: false, Issue: 42,
            IssueTitle: new("Customers can't book a time slot", "مشتری‌ها نمی‌توانند یک بازه‌ی زمانی رزرو کنند"),
        [
            new("bookings", new("Bookings", "رزروها"), ExtensionPageStatus.InReview),
            new("booking-reminder", new("Reminder email", "ایمیل یادآوری"), ExtensionPageStatus.Draft)
        ]),
        new("checkout-fix", "checkout-fix", "sara/57/checkout-fix", 6032, IsShared: false, Issue: 57,
            IssueTitle: new("Checkout fails since the shipping rates changed", "پرداخت از وقتی نرخ‌های ارسال عوض شد خطا می‌دهد"),
        [
            new("checkout", new("Checkout", "پرداخت"), ExtensionPageStatus.Approved)
        ])
    ];

    private static readonly ExtensionBoard[] Boards =
    [
        new("order-flow", WorkbenchBoardKind.HowItWorks, new("How an order reaches the customer", "یک سفارش چطور به مشتری می‌رسد"),
            new("From checkout to the confirmation email", "از پرداخت تا ایمیل تأیید"), 3,
            new("Adds the refund path", "مسیر بازپرداخت اضافه شد"), 0, "main", BitIconName.Flow),
        new("sign-in", WorkbenchBoardKind.HowItWorks, new("How signing in works", "ورود به حساب چطور کار می‌کند"),
            new("Passwords, passkeys and two-factor", "رمز عبور، passkey و تأیید دو مرحله‌ای"), 1,
            new("First version", "نسخه‌ی اول"), 6, "main", BitIconName.Permissions),
        new("payments", WorkbenchBoardKind.Comparison, new("Payment providers for your app", "درگاه‌های پرداخت برای اپ شما"),
            new("Three providers, their fees and payouts", "سه درگاه، کارمزدها و تسویه‌شان"), 2,
            new("Fees read again today", "کارمزدها امروز دوباره خوانده شد"), 1, "main", BitIconName.Money),
        new("email-senders", WorkbenchBoardKind.Comparison, new("Where to send the emails from", "ایمیل‌ها از کجا فرستاده شوند"),
            new("Four services, priced per thousand", "چهار سرویس، قیمت به ازای هر هزار"), 1,
            new("First version", "نسخه‌ی اول"), 9, "main", BitIconName.Mail),
        new("bookings-plan", WorkbenchBoardKind.Plan, new("Bookings, step by step", "رزرو، قدم به قدم"),
            new("Seven steps, from the page to the reminder", "هفت قدم، از صفحه تا یادآوری"), 4,
            new("Reminder moved to a day before", "یادآوری به یک روز قبل رفت"), 0, "bookings", BitIconName.TaskList),
        new("checkout-failure", WorkbenchBoardKind.Report, new("Why checkout failed this morning", "چرا پرداخت امروز صبح خطا داد"),
            new("The shipping rates changed format", "قالب نرخ‌های ارسال عوض شده بود"), 1,
            new("First version", "نسخه‌ی اول"), 0, "checkout-fix", BitIconName.ReportDocument)
    ];

    private static readonly ExtensionTask[] Tasks =
    [
        new("t-bookings", "main", new("Bookings page", "صفحه‌ی رزرو"), ExtensionTaskState.Waiting, 3, 7, 1),
        new("t-checkout", "main", new("Fix checkout", "درست کردن پرداخت"), ExtensionTaskState.Working, 4, 6, 0),
        new("t-deploy", "main", new("Deploy to Test", "انتشار روی Test"), ExtensionTaskState.Done, 5, 5, 0)
    ];

    private static readonly ExtensionRunningApp[] Apps =
    [
        new("main", "your-app", "main", "http://localhost:5030", "https://calm-river-42.trycloudflare.com", "https://localhost:17030", "http://localhost:8025"),
        new("bookings", "bookings", "alex/42/bookings", "http://localhost:5031", "https://quiet-forest-17.trycloudflare.com", "https://localhost:17031", "http://localhost:8026")
    ];
}
