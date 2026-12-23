//+:cnd:noEmit
[assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Boilerplate.Workbench.Infrastructure.Services.WorkbenchBoardCatalog))]

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// A board: a page an agent builds in the Workbench when something is quicker to see than to read, such as how the project
/// ships or options compared side by side (the boards skill, .github/agents/boards.agent.md). It opens at /boards/{Id} and
/// is listed on /boards, newest first, under its <paramref name="Kind"/>. <paramref name="Updated"/> is the day it was made.
/// <paramref name="Tone"/> colors its card: primary, secondary, tertiary, info, success or warning.
/// </summary>
public sealed record WorkbenchBoard(string Id, string TitleKey, string SummaryKey, string IconName, Type ComponentType, DateOnly Updated, string Tone = "primary", WorkbenchBoardKind Kind = WorkbenchBoardKind.HowItWorks)
{
    /// <summary>
    /// Its versions, in any order: every change to the board adds one, numbered one up from the last, with when it was made
    /// and a short note on what changed. The board shows its current version, which opens these notes, newest first
    /// (BoardVersions), and its card on /boards shows the version too.
    /// </summary>
    public IReadOnlyList<WorkbenchBoardVersion> Versions { get; init; } = [];

    /// <summary>The current version, the one with the highest number; none for a board that declares no versions.</summary>
    public WorkbenchBoardVersion? Version => Versions.MaxBy(version => version.Number);

    /// <summary>When it last changed, its current version's moment; none for a board that declares no versions.</summary>
    public DateTimeOffset? LastChanged => Version?.At;

    /// <summary>What orders the list, newest first: when it last changed, or the day it was made.</summary>
    public DateTimeOffset Newest => LastChanged ?? new DateTimeOffset(Updated, TimeOnly.MinValue, TimeSpan.Zero);
}

/// <summary>
/// One version of a board (<see cref="WorkbenchBoard.Versions"/>): its number, from 1 up, the moment it was made with its UTC
/// offset, and what changed in one line, written in the board's own language. <paramref name="NoteKey"/> is a key of
/// WorkbenchStrings, or plain text while a board is being written.
/// </summary>
public sealed record WorkbenchBoardVersion(int Number, DateTimeOffset At, string NoteKey)
{
    /// <summary>A version made at <paramref name="at"/>, written with its UTC offset, as "2026-12-01T08:22:27+01:00".</summary>
    public WorkbenchBoardVersion(int number, string at, string noteKey)
        : this(number, DateTimeOffset.ParseExact(at, "yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture), noteKey)
    {
    }
}

/// <summary>What a board shows, which the boards are grouped by, in this order.</summary>
public enum WorkbenchBoardKind
{
    /// <summary>How parts connect: an architecture, a flow, a deployment, how a part of the project works.</summary>
    HowItWorks,

    /// <summary>Options weighed against each other: providers, libraries, approaches, plans.</summary>
    Comparison,

    /// <summary>A plan with its steps.</summary>
    Plan,

    /// <summary>What was found or done.</summary>
    Report,

    /// <summary>
    /// A guide that teaches a part of the project to a developer or an AI agent new to it, one per topic, after the one that
    /// says who they are for (DocsStartBoard).
    /// </summary>
    Guide
}

/// <summary>
/// The boards the Workbench shows. A new board is added here, in <see cref="Build"/>, and shows up while the Workbench runs,
/// as hot reload has the list built again (<see cref="ClearCache"/>). /boards opens the section's own overview, itself a
/// board (BoardsOverview), which lists them.
/// </summary>
public static class WorkbenchBoardCatalog
{
    private static IReadOnlyList<WorkbenchBoard>? boards;

    private static List<WorkbenchBoard>? built;

    /// <summary>The boards in the order <see cref="Build"/> lists them.</summary>
    private static List<WorkbenchBoard> Built => built ??= [.. Build()];

    public static IReadOnlyList<WorkbenchBoard> Boards => boards ??= [.. Built.OrderByDescending(board => board.Newest)];

    /// <summary>
    /// The boards by kind, each kind's newest first, leaving out the kinds no board has. The guides keep the order
    /// <see cref="Build"/> lists them in, the order they are read in.
    /// </summary>
    public static IEnumerable<(WorkbenchBoardKind Kind, List<WorkbenchBoard> Boards)> Groups =>
        Boards.GroupBy(board => board.Kind)
              .OrderBy(group => group.Key)
              .Select(group => (group.Key, group.Key is WorkbenchBoardKind.Guide ? [.. group.OrderBy(PlaceInBuild)] : group.ToList()));

    // By id: two requests at once can each build the list, so Boards and Built may hold different copies of a board.
    private static int PlaceInBuild(WorkbenchBoard board) => Built.FindIndex(listed => listed.Id == board.Id);

    /// <summary>The name of a kind's group.</summary>
    public static string TitleKeyOf(WorkbenchBoardKind kind) => $"BoardKind{kind}";

    /// <summary>A line under a kind's group on /boards, for the kinds that need one: who the guides are for.</summary>
    public static string? NoteKeyOf(WorkbenchBoardKind kind) => kind is WorkbenchBoardKind.Guide ? nameof(WorkbenchStrings.BoardKindGuideNote) : null;

    /// <summary>
    /// What the Boards page and the home page suggest asking for under "Try asking": one prompt for each kind of board the
    /// page's lead names (a flow drawn, options side by side, numbers to try), none of them for a board <see cref="Build"/>
    /// already has.
    /// </summary>
    public static readonly string[] PromptKeys = [nameof(WorkbenchStrings.BoardsPromptFlow), nameof(WorkbenchStrings.BoardsPromptCompare), nameof(WorkbenchStrings.BoardsPromptNumbers)];

    public static WorkbenchBoard? Find(string? id) => Boards.FirstOrDefault(board => string.Equals(board.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Called by hot reload after it applies an edit (<see cref="System.Reflection.Metadata.MetadataUpdateHandlerAttribute"/>).</summary>
    public static void ClearCache(Type[]? updatedTypes)
    {
        boards = null;
        built = null;
        WorkbenchBoardText.Clear();
    }

    // How this project ships comes with it, and in the Workbench demo two examples of what a board can be; the agents' own
    // boards go next to them. Boards that changed at the same moment keep the order they are listed in.
    private static IEnumerable<WorkbenchBoard> Build() =>
    [
        //#if (IsInsideProjectTemplate == true)
        new("audit-log", nameof(WorkbenchStrings.AuditLogBoardTitle), nameof(WorkbenchStrings.AuditLogBoardSummary), BitIconName.FullHistory, typeof(Components.Pages.Boards.AuditLog.AuditLogBoard), new(2026, 12, 14), "info", WorkbenchBoardKind.Plan)
        {
            Versions =
            [
                new(1, "2026-12-14T17:18:00+01:00", nameof(WorkbenchStrings.AuditLogBoardVersion1)),
                new(2, "2026-12-14T19:30:00+01:00", nameof(WorkbenchStrings.AuditLogBoardVersion2)),
                new(3, "2026-12-14T22:30:00+01:00", nameof(WorkbenchStrings.AuditLogBoardVersion3)),
                new(4, "2026-12-16T16:45:00+01:00", nameof(WorkbenchStrings.AuditLogBoardVersion4))
            ]
        },
        //#endif
        //#if (IsInsideProjectTemplate == true)
        new("payments", nameof(WorkbenchStrings.PaymentsBoardTitle), nameof(WorkbenchStrings.PaymentsBoardSummary), BitIconName.PaymentCard, typeof(PaymentsBoard), new(2026, 11, 25), "success", WorkbenchBoardKind.Comparison)
        {
            Versions =
            [
                new(1, "2026-11-26T01:49:26+01:00", nameof(WorkbenchStrings.PaymentsBoardVersion1)),
                new(2, "2026-11-27T23:03:10+01:00", nameof(WorkbenchStrings.PaymentsBoardVersion2))
            ]
        },
        //#endif
        new("deploy", nameof(WorkbenchStrings.DeployBoardTitle), nameof(WorkbenchStrings.DeployBoardSummary), BitIconName.Rocket, typeof(DeployBoard), new(2026, 11, 25), "primary", WorkbenchBoardKind.HowItWorks)
        {
            Versions =
            [
                new(1, "2026-11-26T01:49:26+01:00", nameof(WorkbenchStrings.DeployBoardVersion1)),
                new(2, "2026-12-08T20:00:00+01:00", nameof(WorkbenchStrings.DeployBoardVersion2))
            ]
        },
        //#if (IsInsideProjectTemplate == true)
        new("add-building", nameof(WorkbenchStrings.SampleFlowBuildings), nameof(WorkbenchStrings.AddBuildingBoardSummary), BitIconName.Flow, typeof(AddBuildingBoard), new(2026, 11, 25), "info", WorkbenchBoardKind.HowItWorks)
        {
            Versions = [new(1, "2026-11-27T20:46:54+01:00", nameof(WorkbenchStrings.AddBuildingBoardVersion1))]
        },
        //#endif
        // The guides, in reading order, which their group keeps: what they are and who they are for first, then one per
        // topic, from the data up to the platforms and the public site.
        new(DocsStartBoard.Id, nameof(WorkbenchStrings.DocsStartBoardTitle), nameof(WorkbenchStrings.DocsStartBoardSummary), BitIconName.ReadingMode, typeof(DocsStartBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions = [new(1, "2026-12-05T23:50:00+01:00", nameof(WorkbenchStrings.DocsStartBoardVersion1))]
        },
        new("efcore", "Entity Framework Core", "How the project's data reaches the database: the context, entities, Version, nullability, configurations and migrations, stop by stop.", BitIconName.Database, typeof(EfCoreTourBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T15:05:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                //#if (offlineDb == true)
                new(2, "2026-12-23T18:55:00+01:00", "Migrations are for the server's database only; what a device keeps is in the Offline data guide.")
                //#endif
            ]
        },
        new("dtos-mapperly", "DTOs and Mapperly", "What crosses the wire between client and server: DTOs, AppJsonContext, Mapperly's Project, Map and Patch, stop by stop.", BitIconName.Switch, typeof(MapperlyBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions = [new(1, "2026-12-05T16:30:00+01:00", "The whole topic as a guided tour, with a check at each stop.")]
        },
        new("api-odata", "API controllers and OData", "How the api reads, pages, filters and writes data, keeps it to what each user may see, and how the client calls it, stop by stop.", BitIconName.Code, typeof(ApiODataBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions = [new(1, "2026-12-05T18:30:00+01:00", "The whole topic as a guided tour, with a check at each stop.")]
        },
        new("background-jobs", "Cancellation and background jobs", "What happens to work the user leaves: CancellationToken, NavigationLock and Hangfire's background jobs, stop by stop.", BitIconName.RecurringTask, typeof(BackgroundJobsBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions = [new(1, "2026-12-05T18:00:00+01:00", "The whole topic as a guided tour, with a check at each stop.")]
        },
        new("localization", "Localization", "How texts, rules and messages reach the user in their language: resx files, the localizer, DTOs, bit translate and the culture in the URL, stop by stop.", BitIconName.Translate, typeof(LocalizationBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T17:30:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Names the Linux app beside the other native apps.")
            ]
        },
        new("error-handling", "Exceptions and error handling", "Known and unknown exceptions, what the user sees, WithData and WithExtensionData, WrapHandled and each app's handler, stop by stop.", BitIconName.ErrorBadge, typeof(ErrorHandlingBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T19:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Adds the Linux app, which builds MauiExceptionHandler too.")
            ]
        },
        new("identity", "ASP.NET Core Identity", "How users sign in and what they may do: the two ways in, JWTs and sessions, roles, features and policies, one-time codes, external providers, Keycloak and OAuth, stop by stop.", BitIconName.Permissions, typeof(IdentityBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T19:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                //#if (offlineDb == true)
                new(2, "2026-12-23T18:55:00+01:00", "Deleting the account deletes the user's offline data on the device too.")
                //#endif
            ]
        },
        new("blazor-pages", "Blazor pages, components, styling and navigation", "How a page is built, routed, titled, put in the menus and styled to the theme: the three files, the base classes, PageUrls, AppPageData, scoped SCSS and bit BlazorUI, stop by stop.", BitIconName.Page, typeof(BlazorPagesBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T19:30:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Names the Linux app beside the other native apps."),
                new(3, "2026-12-21T08:52:00+01:00", "AppBitParams makes each params object in a BitDeferredParams.")
            ]
        },
        new("dependency-injection", "Dependency injection", "Where each app registers its services: the layers, each app's chain, an implementation per app, AddSessioned and owned services, stop by stop.", BitIconName.Stack, typeof(ServiceRegistrationBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T20:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Adds the Linux app's chain, AddClientLinuxProjectServices, and its column in the table.")
            ]
        },
        new("configuration", "Configuration (appsettings.json)", "Where each setting lives and which file wins on each app and server: the appsettings files, environments, Development values, settings classes and their validation, stop by stop.", BitIconName.Settings, typeof(ConfigurationBoard), new(2026, 12, 6), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T20:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-06T23:00:00+01:00", "The deployed environments' render mode is Blazor Auto, or WebAssembly with the offline database."),
                new(3, "2026-12-08T20:00:00+01:00", "Adds the Linux app, which reads appsettings files of its own.")
            ]
        },
        new("typescript-interop", "TypeScript, the build and JavaScript interop", "How TypeScript and SCSS become app.js and app.css on every build with tsc, esbuild and sass, and how C# and JavaScript call each other, stop by stop.", BitIconName.TypeScriptLanguage, typeof(TypeScriptBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T20:30:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Names the Linux app, which loads Client.Maui's index.html.")
            ]
        },
        new("blazor-modes-pwa", "Blazor modes, pre-rendering and PWA", "How the app starts and loads on each platform: the host pages, the Blazor mode, pre-rendering, the service worker's modes and what it caches, stop by stop.", BitIconName.Devices3, typeof(BlazorModesBoard), new(2026, 12, 6), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T20:30:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-06T23:00:00+01:00", "A deployed app runs Blazor Auto, or WebAssembly with the offline database, and the CD compiles its WebAssembly app ahead of time."),
                new(3, "2026-12-07T12:00:00+01:00", "The WebAssembly app runs on the interpreter; the CD's ahead-of-time compilation is a commented step to turn on."),
                new(4, "2026-12-08T20:00:00+01:00", "Names the Linux app beside the other native apps."),
                new(5, "2026-12-12T22:05:52+01:00", "Names the service worker mode the project ships with: FullOffline with the offline database, NoPrerender without it."),
                //#if (offlineDb != true)
                new(6, "2026-12-13T18:10:00+01:00", "Blazor Auto starts on the server and keeps a device there until it measures fast enough; the InitialPrerender demo is todo.bitfabric.co."),
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                new(6, "2026-12-13T18:10:00+01:00", "The InitialPrerender demo is todo.bitfabric.co."),
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
                //#if (module == "Sales")
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                new(7, "2026-12-17T20:00:00+01:00", "The store ships pre-rendered, with the service worker in AlwaysPrerender."),
                new(8, "2026-12-23T18:55:00+01:00", "Offline use: data the app keeps on the device, whichever library keeps it.")
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#else
                new(7, "2026-12-23T18:55:00+01:00", "Offline use: data the app keeps on the device, whichever library keeps it.")
                //#endif
            ]
        },
        //#if (offlineDb == true)
        new("offline-data", OfflineDataFacts.Title, OfflineDataFacts.Summary, BitIconName.CloudNotSynced, typeof(OfflineDataBoard), new(2026, 12, 23), "primary", WorkbenchBoardKind.Guide)
        {
            Versions = [new(1, "2026-12-23T18:55:00+01:00", "The whole topic as a guided tour, with a check at each stop.")]
        },
        //#endif
        new("force-update", "Force update", "How an app too old for the server is made to update on its very next request: the headers, ForceUpdateMiddleware, SupportedAppVersions, the snack bar and each platform's update, stop by stop.", BitIconName.Download, typeof(ForceUpdateBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T21:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Adds the Linux app: MinimumSupportedLinuxAppVersion and its update through Velopack."),
                new(3, "2026-12-13T01:20:00+01:00", "The hub connection's excerpt reaches the server at the app's own HttpClient address.")
            ]
        },
        new("response-caching", "Response caching", "How a page or an api answer is cached in the app's memory, the browser, the CDN edge and the output cache, who may share it, how a change purges it, and which caches keep each case, stop by stop.", BitIconName.SpeedHigh, typeof(ResponseCachingBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T21:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Names the Linux app beside the other native apps."),
                new(3, "2026-12-13T18:10:00+01:00", "Adds Case by case: which caches keep a pre-rendered page and a JSON api answer, by language, sign-in and more."),
                //#if (module == "Sales" && cloudflare == true)
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                new(4, "2026-12-17T20:00:00+01:00", "The store ships with Cloudflare's edge cache on outside Development.")
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
            ]
        },
        new("logging-telemetry-health", "Logging, OpenTelemetry and health checks", "How the app logs, traces and measures, where its telemetry goes and what is sampled, and how its health checks tell a load balancer and bit Fabric how it is, stop by stop.", BitIconName.Health, typeof(LoggingBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T21:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Adds the Linux app's loggers and its Sentry.")
            ]
        },
        new("ci-cd", "CI/CD pipeline and environments", "How a change reaches Test and Production: AppEnvironment, the workflows and their tags, CI inside each deployment, the server's and the apps' builds, and each environment's secrets, stop by stop.", BitIconName.BuildQueue, typeof(CiCdBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T21:30:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Adds the Linux app's job and LINUX_UPDATE_FILES_URL."),
                //#if (aspire == true)
                new(3, "2026-12-13T18:10:00+01:00", "Adds Zero downtime: why a new required column takes two releases. A setting only the server reads goes out by re-running deploy server, with no build.")
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                new(3, "2026-12-13T18:10:00+01:00", "Settings and secrets: a value built into the apps needs a new build.")
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
            ]
        },
        new("automated-testing", "Automated testing (Unitigration tests)", "How the tests run the real app and fake only what they must: the test server, AppClient, Playwright, bUnit, unit tests, fast tests, running them and CI, stop by stop.", BitIconName.TestBeaker, typeof(TestingBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T22:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-13T18:10:00+01:00", "Adds Fast tests: the FastTest category, what goes in it, and running it alone after every edit."),
                new(3, "2026-12-23T18:55:00+01:00", "The first test server migrates the database before it configures the middlewares.")
            ]
        },
        new("agent-skills", "Available Agent Skills", "Which of the project's skills fits a task, how the agent picks one, ai-dlc and the skills its phases call, and where a skill lives, stop by stop.", BitIconName.Robot, typeof(AgentSkillsBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T21:30:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "run-app runs the Linux app too.")
            ]
        },
        new("project-files", "The project's root files", "What each file at the root does: .editorconfig, global.json, the solutions, Directory.Build.props and Directory.Packages.props, bit clean, git, the IDEs, the AI tools, bit.json, the workflows and the dev container, stop by stop.", BitIconName.FabricFolder, typeof(ProjectFilesBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T22:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Adds Client.Linux to the solution, and the Linux constant it defines.")
            ]
        },
        new("aspire", ".NET Aspire", "How the app host runs and wires everything the app needs: its resources, WithReference and WaitFor, run and publish modes, the dashboard, the database tools, containers between runs and publishing, stop by stop.", BitIconName.Org, typeof(AspireBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions = [new(1, "2026-12-05T22:30:00+01:00", "The whole topic as a guided tour, with a check at each stop.")]
        },
        new("maui-blazor-hybrid", ".NET MAUI and Blazor Hybrid", "How the project's pages become Android, iOS, macOS, Windows and Linux apps: running them, MauiProgram, BlazorWebView and its version, each app's services, app links, the store version, Client.Windows and Client.Linux, stop by stop.", BitIconName.Devices3, typeof(BlazorHybridBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T22:30:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-10T09:02:00+01:00", "App links: the webcredentials entitlement, and the same files share the domain's passkeys with the apps."),
                new(3, "2026-12-10T09:12:00+01:00", "Adds the Linux app, Client.Linux: how it builds Client.Maui's files on GTK 4, running it, and what it doesn't have yet."),
                new(4, "2026-12-13T18:10:00+01:00", "Running the iOS app from Windows, with Visual Studio paired to a Mac on the network."),
                new(5, "2026-12-15T19:42:00+01:00", "Client.Windows hosts its pages with WindowsBlazorWebView on WebView2Aot and publishes with Native AOT; Windows 7 SP1 gets a build of its own.")
            ]
        },
        new("messaging", MessagingFacts.Title, MessagingFacts.Summary, BitIconName.Message, typeof(MessagingBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T23:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Adds the Linux app, which has no push notifications yet.")
            ]
        },
        new("in-app-dev-tools", "In-app dev tools (bit BevTools)", "How to open the app's own developer tools on any device and what they show: the ways in, where it runs, its panels, the App tab's report and buttons, and a tab of your own, stop by stop.", BitIconName.Bug, typeof(DevToolsBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T23:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-08T20:00:00+01:00", "Names the Linux app beside the other native apps."),
                //#if (offlineDb == true)
                new(3, "2026-12-23T18:55:00+01:00", "Clear app files sends the offline changes that wait, then deletes everyone's offline data on the device.")
                //#endif
            ]
        },
        new("webauthn", "WebAuthn and passwordless sign-in", "How users sign in with a passkey on the web and in the apps: the credential table, IWebAuthnService, the apps' native passkey apis, your domain's asset links, enrolling, signing in, elevated access, Fido2NetLib and the relying party, stop by stop.", BitIconName.Fingerprint, typeof(WebAuthnBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions =
            [
                new(1, "2026-12-05T23:00:00+01:00", "The whole topic as a guided tour, with a check at each stop."),
                new(2, "2026-12-09T22:15:00+01:00", "The apps make passkeys through the platform's own api, for the web app's domain, instead of a browser page on localhost."),
                new(3, "2026-12-10T09:12:00+01:00", "Adds the Linux app, which offers no passkey: MAUI's Passkeys has no Linux implementation.")
            ]
        },
        //#if (database == "PostgreSQL" || database == "SqlServer")
        //#if (module == "Admin" || module == "Sales")
        new("semantic-search", SemanticSearchFacts.Title, SemanticSearchFacts.Summary, BitIconName.SearchData, typeof(SemanticSearchBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions = [new(1, "2026-12-05T23:30:00+01:00", "The whole topic as a guided tour, with a check at each stop.")]
        },
        //#endif
        //#endif
        new("landing-page", "Landing page", "The public site beside the app: its two projects, the nine samples, the waitlist and store links, the chat, search engines, caching and making a sample your home page, stop by stop.", BitIconName.Globe, typeof(LandingBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
        {
            Versions = [new(1, "2026-12-05T23:30:00+01:00", "The whole topic as a guided tour, with a check at each stop.")]
        }
    ];
}
