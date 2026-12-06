namespace Bit.Fabric.Workbench.Components.Pages.Boards.DocsFindings;

/// <summary>What a defect is: a bug, a text that tells a developer or an AI agent something the code doesn't do, or a typo or tidy-up.</summary>
public enum DocsDefectKind { Bug, Misleading, Tidy }

/// <summary>How a defect was confirmed on the branch: its line read and found to hold, or read but only running the app would prove it.</summary>
public enum DocsDefectEvidence { Checked, ReadNotRun }

/// <summary>One of bit Boilerplate's .docs guides, with the route of the Guide board that replaced it on the template's Workbench.</summary>
public sealed record DocsGuide(int Number, string Title, string? Route);

/// <summary>
/// A defect found in the template's code while its guide became a board: what is wrong, what it causes, where (file and line
/// on the branch), a short excerpt of that line, how it was confirmed, the guide whose board found it and whether bit Fabric
/// has the same line.
/// </summary>
public sealed record DocsDefect(string Id, DocsDefectKind Kind, string What, string Effect, string Where, string Excerpt,
    DocsDefectEvidence Evidence, int Guide, bool InFabric = false, string? EvidenceNote = null);

/// <summary>Where a guide and the code disagreed, which its board settled for the code: what the guide said, what the code does, and the file.</summary>
public sealed record DocsDisagreement(string Said, string Does, string File);

/// <summary>
/// The guides of bit Boilerplate that became Guide boards on bitfoundation/bitfabric#353 (yasmoradi/352/docs-boards), where
/// each guide disagreed with the code, and the defects found in the code on the way. From each guide agent's report, read
/// on 5 December 2026; every defect's line was opened again on the branch at 10ce6b2d. Guide 01 was compared by hand.
/// Adding a guide is data only: its entry in Guides, its disagreements, its defects.
/// </summary>
public static class DocsFindingsFacts
{
    public const string ReadOn = "5 December 2026";

    public const string Commit = "3efffbda";

    public static readonly DocsGuide[] Guides =
    [
        new(1, "Entity Framework Core", "/boards/efcore"),
        new(2, "DTOs and Mapperly", "/boards/dtos-mapperly"),
        new(3, "API controllers and OData", "/boards/api-odata"),
        new(4, "Background jobs and CancellationToken", "/boards/background-jobs"),
        new(5, "Localization", "/boards/localization"),
        new(6, "Exception handling", "/boards/error-handling"),
        new(7, "ASP.NET Core Identity", "/boards/identity"),
        new(8, "Blazor pages, styling and navigation", "/boards/blazor-pages"),
        new(9, "Dependency injection", "/boards/dependency-injection"),
        new(10, "Configuration", "/boards/configuration"),
        new(11, "TypeScript and JavaScript interop", "/boards/typescript-interop"),
        new(12, "Blazor modes, pre-rendering and PWA", "/boards/blazor-modes-pwa"),
        new(13, "Force update", "/boards/force-update"),
        new(14, "Response caching", "/boards/response-caching"),
        new(15, "Logging, telemetry and health checks", "/boards/logging-telemetry-health"),
        new(16, "CI/CD and environments", "/boards/ci-cd"),
        new(17, "Automated testing", "/boards/automated-testing"),
        new(18, "Agent skills", "/boards/agent-skills"),
        new(19, "The project's root files", "/boards/project-files"),
        new(20, ".NET Aspire", "/boards/aspire"),
        new(21, ".NET MAUI and Blazor Hybrid", "/boards/maui-blazor-hybrid"),
        new(22, "Messaging", "/boards/messaging"),
        new(23, "In-app dev tools", "/boards/in-app-dev-tools"),
        new(24, "WebAuthn and passwordless", "/boards/webauthn"),
        new(25, "Semantic search (RAG)", "/boards/semantic-search"),
        new(26, "Landing page", "/boards/landing-page")
    ];

    /// <summary>Most serious first within each kind: what users or security meet, then what callers and developers meet.</summary>
    public static readonly DocsDefect[] Defects =
    [
        // Bugs.
        new("send-otp-untrusted", DocsDefectKind.Bug,
            "A sign-in code goes to every signed-in device of the account, trusted or not.",
            "A device that skipped the second step still sees new sign-in codes; the two-step code goes to trusted ones only.",
            "Server.Api/Features/Identity/IdentityController.cs:551, 562 (vs :634)",
            "customSubscriptionFilter: s => s.UserSession!.UserId == user.Id",
            DocsDefectEvidence.Checked, 7, InFabric: true),
        new("odata-top-cap", DocsDefectKind.Bug,
            "Lists that page themselves skip the 100-row cap.",
            "A caller can ask for any number of rows, and one that sends no $top gets them all.",
            "Server.Api/Features/Categories/CategoryController.cs:29-34, and the Product, Tenant and Todo lists",
            "odataQuery.ApplyTo(Get(), ignoreQueryOptions: Top | Skip) ... .TakeIf(odataQuery.Top is not null, odataQuery.Top?.Value)",
            DocsDefectEvidence.Checked, 3, InFabric: true, EvidenceNote: "OData's side read in its source"),
        new("show-message-link", DocsDefectKind.Bug,
            "A real-time message's link never opens in a desktop browser.",
            "Clicking its notification does nothing; only Chrome on Android follows the link.",
            "Client.Core/Components/AppClientCoordinator.cs:316 (sent by RoleManagementController.cs:413)",
            "await notification.Show(\"Boilerplate SignalR\", new() { ..., Data = data })",
            DocsDefectEvidence.Checked, 22, InFabric: true, EvidenceNote: "Butil's script read, not run"),
        new("sales-embeddings", DocsDefectKind.Bug,
            "With the Sales module alone, product search finds nothing once embeddings are on.",
            "Only the Admin module's product editor writes embeddings, and the seeded products have none.",
            "Server.Api/Features/Products/ProductEmbeddingService.cs:30; template.json:839-844",
            "// Note that test products data that have been seeded do not have embeddings",
            DocsDefectEvidence.Checked, 25),
        new("negative-try-again", DocsDefectKind.Bug,
            "Six \"wait before asking again\" errors send a negative wait.",
            "An app or api caller counting down from TryAgainIn gets a negative time; two lockout messages word one too.",
            "Server.Api/Features/Identity/IdentityController.cs:521-524, :593; its EmailConfirmation, PhoneConfirmation and ResetPassword parts",
            "var resendDelay = (TimeProvider.GetUtcNow() - user.OtpRequestedOn) - AppSettings.Identity.OtpTokenLifetime;",
            DocsDefectEvidence.Checked, 6, InFabric: true),
        new("offline-todo-api", DocsDefectKind.Bug,
            "With the offline database on, the plain to-do api still ships.",
            "Its hard deletes skip the sync's tombstones, the clash its own comment warns of.",
            "template.json:899-902; Server.Api/Features/Todo/TodoItemController.cs:5-8",
            "It is NOT emitted when offlineDb == true (see .template.config/template.json)",
            DocsDefectEvidence.Checked, 4),
        new("msix-version", DocsDefectKind.Bug,
            "The MAUI Windows package's version breaks past app version 0.65.535.",
            "Its fourth part is the Android version code (1.0.0 gives 1000000), over Windows' 65535 limit.",
            "Client.Maui/Boilerplate.Client.Maui.csproj:53-61; Tests/Features/TemplateConfig/HybridHostHardeningTests.cs:36-40",
            "$([MSBuild]::Multiply($(MajorVersion), 1000000))",
            DocsDefectEvidence.ReadNotRun, 21, InFabric: true, EvidenceNote: "the test's own note still says 6.56.0, an older formula"),
        new("belemetry-on-demand", DocsDefectKind.Bug,
            "Dev tools opened on demand in the browser get no Support panel.",
            "Outside Development, Belemetry's part of BevTools is set to lazy load but nothing loads it.",
            "Client.Web/Boilerplate.Client.Web.csproj:57; Client.Core/.../IClientCoreServiceCollectionExtensions.cs:31-55",
            "<BlazorWebAssemblyLazyLoad ... Include=\"Bit.BevTools.Belemetry.wasm\" /> (no AdditionalAssemblies)",
            DocsDefectEvidence.ReadNotRun, 23, InFabric: true),
        new("tests-share-sqlite", DocsDefectKind.Bug,
            "The tests and the running app share one SQLite file.",
            "A test run with Aspire writes into, and can break, the database of the app running on the machine.",
            "Server.AppHost/Infrastructure/Extensions/IDistributedApplicationBuilderExtensions.cs:135, 149",
            "var databasePath = Path.GetTempPath(); ... builder.AddSqlite(\"sqlite\", databasePath, \"BoilerplateDb.db\")",
            DocsDefectEvidence.Checked, 17),
        new("ide0161-build", DocsDefectKind.Bug,
            "The file-scoped namespace rule never fails a command-line build.",
            "IDE0161 is an error, but without EnforceCodeStyleInBuild dotnet build and CI don't run it.",
            "src/Directory.Build.props:9",
            "<WarningsAsErrors>$(WarningsAsErrors);CS0114;CS8785;RZ10012;ASP0018;IDE0161</WarningsAsErrors>",
            DocsDefectEvidence.ReadNotRun, 19, InFabric: true),

        // Texts that misinform a developer or an AI agent.
        new("devmcp-description", DocsDefectKind.Misleading,
            "The dev MCP tool tells AI agents no token is in the report.",
            "The report shows a token's first and last 10 characters, and redacts 9 headers, not 2.",
            "Server.Api/Infrastructure/DevMcp/DevMcpDiagnosticTools.cs:26",
            "Authorization is reduced to its scheme and Cookie to its cookie names, so no token or session value is in the answer.",
            DocsDefectEvidence.Checked, 23, InFabric: true),
        new("clipboard-comment", DocsDefectKind.Misleading,
            "The Windows permission comment says one kind is allowed; the code allows three.",
            "It calls silent clipboard reading a risk, as ads run in the page, yet the code allows it silently.",
            "Client.Maui/MauiProgram.cs:247-262 (mirror: Client.Windows/Program.cs:171-178)",
            "Answers one permission kind ... or CoreWebView2PermissionKind.ClipboardRead",
            DocsDefectEvidence.Checked, 21, InFabric: true),
        new("translator-key-comment", DocsDefectKind.Misleading,
            "The translator's settings invite putting the AI key in a file git keeps.",
            "A key written there is pushed with the code.",
            "Bit.ResxTranslator.json:18",
            "\"ApiKey__Comment\": \"API key can be set here OR via [OpenAI__ApiKey] environment variable\"",
            DocsDefectEvidence.Checked, 19, InFabric: true),
        new("apphub-clients-user", DocsDefectKind.Misleading,
            "AppHub's comment says Clients.User reaches all of a user's tabs.",
            "A connection's user is fixed when it opens: a tab that signs in later is missed, one that signed out still gets messages.",
            "Server.Api/Infrastructure/SignalR/AppHub.cs:9-10",
            "`Clients.User(userId)` sends messages to all open browser tabs or applications associated with a specific user.",
            DocsDefectEvidence.Checked, 22, InFabric: true, EvidenceNote: "SignalR's rule read, not run"),
        new("gemini-review", DocsDefectKind.Misleading,
            "Gemini's review command says it reviews uncommitted changes by default.",
            "The review skill reviews the branch against origin/main.",
            ".gemini/commands/review.toml:8",
            "Scope to review (defaults to the uncommitted changes if empty): {{args}}",
            DocsDefectEvidence.Checked, 18),
        new("gemini-ai-dlc", DocsDefectKind.Misleading,
            "Gemini's ai-dlc command says each change is tried on Test and merged once CI passes.",
            "The skill deploys to Test only when asked, and a pull request runs no workflow.",
            ".gemini/commands/ai-dlc.toml:1",
            "a branch and a git worktree off main, tried on Test, and a pull request into main merged ... once CI passes",
            DocsDefectEvidence.Checked, 18),
        new("ai-dlc-stubs", DocsDefectKind.Misleading,
            "The ai-dlc stubs describe the short track differently from the skill.",
            "An agent that reads only the stub misses that a bug gets a failing test first.",
            ".claude/skills/ai-dlc/SKILL.md:3, .agents/skills/ai-dlc/SKILL.md:3",
            "a known bug or a change that stays inside one feature is reproduced, fixed and validated",
            DocsDefectEvidence.Checked, 18, EvidenceNote: "localize-strings and workbench differ in wording only"),
        new("hangfire-isolated-comment", DocsDefectKind.Misleading,
            "The diagnostic report calls the isolated job storage in-memory.",
            "It is a SQLite file in App_Data, which survives a restart.",
            "Shared/Features/Diagnostic/DeploymentConfigurationDto.cs:67",
            "In-memory Hangfire storage: jobs do not survive a restart, and no other instance sees them.",
            DocsDefectEvidence.Checked, 4, InFabric: true),
        new("diagnostic-two-headers", DocsDefectKind.Misleading,
            "The diagnostic service's summary says two headers carry a credential.",
            "Nine are redacted.",
            "Server.Api/Features/Diagnostic/ServerDiagnosticService.cs:39-40",
            "Headers come back as they arrived, except the two carrying a credential",
            DocsDefectEvidence.Checked, 23, InFabric: true),
        new("apphost-testing-comment", DocsDefectKind.Misleading,
            "The AppHost calls its run-mode block \"only for testing\".",
            "That block also adds MailPit, the Windows app and the containers kept between runs.",
            "Server.AppHost/Program.cs:174",
            "if (builder.ExecutionContext.IsRunMode) // The following project is only added for testing purposes.",
            DocsDefectEvidence.Checked, 20, InFabric: true),
        new("passwordless-example", DocsDefectKind.Misleading,
            "A commented example in the passwordless tab calls a method that doesn't exist.",
            "Uncommented, it doesn't build; it should ask webAuthnService.",
            "Client.Core/Components/Pages/Settings/Account/PasswordlessTab.razor.cs:41",
            "//var userIds = await JSRuntime.GetWebAuthnConfiguredUserIds();",
            DocsDefectEvidence.Checked, 24, InFabric: true),
        new("exception-thrown", DocsDefectKind.Misleading,
            "The client waits for EXCEPTION_THROWN, which nothing sends.",
            "Its comment promises server errors that never arrive; the handler is dead code.",
            "Client.Core/Components/AppClientCoordinator.cs:68; Shared/Infrastructure/Services/SharedAppMessages.cs:21",
            "PubSubService.Subscribe(SharedAppMessages.EXCEPTION_THROWN, async (payload) =>",
            DocsDefectEvidence.Checked, 22, InFabric: true),
        new("scaffold-entity-use-when", DocsDefectKind.Misleading,
            "The scaffold-entity stubs don't say when to use it.",
            "The only skill stubs with no \"Use when\" sentence for an agent to pick them by.",
            ".claude/skills/scaffold-entity/SKILL.md:3, .agents/skills/scaffold-entity/SKILL.md:3",
            "Scaffolds a CRUD entity across every layer ... once its fields, rules and screens are settled.",
            DocsDefectEvidence.Checked, 18),

        // Typos and tidy-ups.
        new("privilaged", DocsDefectKind.Tidy,
            "\"Privilaged process\" in the diagnostic report.",
            "A typo users of the dev tools read.",
            "Client.Core/Components/Layout/Diagnostic/DiagnosticReport.razor.cs:147",
            "runtime.AppendLine($\"Privilaged process: {Environment.IsPrivilegedProcess}\");",
            DocsDefectEvidence.Checked, 23, InFabric: true),
        new("sucsess-keys", DocsDefectKind.Tidy,
            "Two resource keys spell Success as \"Sucsess\".",
            "EnablePasswordlessSucsessMessage and DisablePasswordlessSucsessMessage, in every language file.",
            "Shared/Resources/AppStrings.resx:1179, 1185",
            "<data name=\"EnablePasswordlessSucsessMessage\" xml:space=\"preserve\">",
            DocsDefectEvidence.Checked, 24, InFabric: true),
        new("test-token-namespace", DocsDefectKind.Tidy,
            "TestAuthTokenProvider's namespace doesn't match its folder.",
            "Its neighbours in Infrastructure/Services use Tests.Infrastructure.Services.",
            "Tests/Infrastructure/Services/TestAuthTokenProvider.cs:1",
            "namespace Boilerplate.Tests.Services;",
            DocsDefectEvidence.Checked, 17, InFabric: true),
        new("storage-mirror-count", DocsDefectKind.Tidy,
            "The storage mirror says \"all four\" over five implementations.",
            "Also \"browser will uses\" in TestStorageService's summary.",
            "Tests/Infrastructure/Services/TestStorageService.cs:6, 11 (and its mirrors)",
            "// IStorageServiceContractTests pins the behaviour all four must share.",
            DocsDefectEvidence.Checked, 17, InFabric: true),
        new("tests-init-comment", DocsDefectKind.Tidy,
            "An unfinished sentence on the test run's Aspire host.",
            "The dash clause never closes.",
            "Tests/Infrastructure/TestsAssemblyInitializer.cs:20",
            "/// The running Aspire host - with real backing containers such as Redis",
            DocsDefectEvidence.Checked, 17, InFabric: true),
        new("owining", DocsDefectKind.Tidy,
            "\"OwiningComponentBase\" for OwningComponentBase.",
            "A typo in a comment.",
            "Client.Core/Components/AppComponentBase.cs:288",
            "await DisposeAsyncCore(); // Would dispose OwiningComponentBase's ScopedServices",
            DocsDefectEvidence.Checked, 9, InFabric: true),
        new("mainactivity-typo", DocsDefectKind.Tidy,
            "\"when the is running\" in MainActivity.",
            "A word is missing: the app.",
            "Client.Maui/Platforms/Android/MainActivity.cs:154",
            "// Handling universal deep links handling when the is running.",
            DocsDefectEvidence.Checked, 21, InFabric: true),
        new("checkout", DocsDefectKind.Tidy,
            "\"Checkout\" where the comments mean \"Check out\".",
            "Four local http server files.",
            "Client.Core/.../ILocalHttpServer.cs:3, NoopLocalHttpServer.cs:3, MauiLocalHttpServer.cs:12, WindowsLocalHttpServer.cs:12",
            "// Checkout Client.web/wwwroot/web-interop-app.html's comments.",
            DocsDefectEvidence.Checked, 24, InFabric: true),
        new("ios-indent", DocsDefectKind.Tidy,
            "The iOS line of the MAUI services is indented less than its neighbours.",
            "Formatting only.",
            "Client.Maui/MauiProgram.Services.cs:78",
            "        services.AddClientMauiProjectIosServices(builder.Configuration);",
            DocsDefectEvidence.Checked, 21, InFabric: true),
        new("vscode-nesting", DocsDefectKind.Tidy,
            "VS Code's json nesting repeats one pattern twice.",
            "The second pattern adds nothing.",
            ".vscode/settings.json:83",
            "\"*.json\": \"$(capture).*.json, $(capture).*.json\",",
            DocsDefectEvidence.Checked, 19, InFabric: true),
        new("slnx-clean-sh", DocsDefectKind.Tidy,
            "The solution lists Clean.bat but not Clean.sh.",
            "macOS and Linux users don't see their clean script in the IDE.",
            "Boilerplate.slnx:12",
            "<File Path=\"Clean.bat\" />",
            DocsDefectEvidence.Checked, 19, InFabric: true),
        new("slnx-tab", DocsDefectKind.Tidy,
            "The solution's AGENTS.md line is indented with a tab.",
            "Every other line uses spaces.",
            "Boilerplate.slnx:11",
            "\t<File Path=\"AGENTS.md\" />",
            DocsDefectEvidence.Checked, 19),
        new("keycloak-runmode", DocsDefectKind.Tidy,
            "AddKeycloak checks for run mode again.",
            "Its only caller already does; the check never fails.",
            "Server.AppHost/Infrastructure/Extensions/IDistributedApplicationBuilderExtensions.cs:26 (caller: Program.cs:38)",
            "if (builder.ExecutionContext.IsRunMode) { keycloak.WithRealmImport(\"./Infrastructure/Realms\"); }",
            DocsDefectEvidence.Checked, 20),
        new("docs-test-example", DocsDefectKind.Tidy,
            "A test's comments cite the deleted guide 24 as their example file name.",
            "With every guide gone, no file name with parentheses is left to justify them.",
            "Tests/Features/Documentation/DocumentationTruthTests.cs:56, 60",
            "(<c>.docs/24- WebAuthn and Passwordless Authentication (Advanced).md</c>)",
            DocsDefectEvidence.Checked, 24),
        new("sitemap-noindex", DocsDefectKind.Tidy,
            "The sitemap knows noindex pages only by their /waitlist/ path.",
            "A new noindex page anywhere else lands in the sitemap; only a comment warns.",
            "LandingPage.Server/Features/Seo/SeoEndpoints.cs:13-17",
            "template.Contains(\"/waitlist/\") is false",
            DocsDefectEvidence.Checked, 26),
        new("store-badges-ipod", DocsDefectKind.Tidy,
            "The store badges miss iPod; /download catches it.",
            "On an iPod touch the App Store badge isn't put first.",
            "LandingPage.Client/Components/Common/StoreBadges.razor.cs:35 (DownloadEndpoints.cs:39-41)",
            "userAgent.Contains(\"iPhone\", …) || userAgent.Contains(\"iPad\", …) => LandingPlatform.iOS",
            DocsDefectEvidence.Checked, 26)
    ];

    /// <summary>Per guide, the ones that matter most first.</summary>
    public static readonly Dictionary<int, DocsDisagreement[]> Disagreements = new()
    {
        [1] =
        [
            new("Version is a row version in SQL Server.", "A concurrency token on every database: rowversion, PostgreSQL's xmin, and on SQLite and MySQL the app raises it on each save.", "Server.Api/Infrastructure/Data/AppDbContext.cs"),
            new("Categories, products and to-dos are in every project.", "Categories and products come only with the Admin or Sales module, to-dos only with the sample or the offline database.", ".template.config/template.json"),
            new("A category's name is unique.", "Unique within its tenant when multi-tenancy is on.", "Server.Api/Features/Categories/CategoryConfiguration.cs")
        ],
        [2] =
        [
            new("Mapperly makes renames safe.", "Its unmatched-name warnings (RMG012, RMG020) are off, so a rename silently stops a member being copied.", "src/Directory.Build.props"),
            new("One shared Mapper class, with a Patch for ProductDto on the client.", "A mapper per feature, such as CategoriesMapper and IdentityMapper; no such Patch.", "Server.Api/Features/*/...Mapper.cs"),
            new("Update returns entityToUpdate.Map().", "It returns await Get(id); Create and Update call Validate first.", "Server.Api/Features/Categories/CategoryController.cs"),
            new("Identity's DTOs go in AppJsonContext.", "They go in IdentityJsonContext, server-only types in ServerJsonContext.", "Shared/.../IdentityJsonContext.cs"),
            new("ProfileSection's excerpt.", "It fills its form from the user, then patches the server's answer back into the user.", "Client.Core/.../ProfileSection.razor.cs"),
            new("UserDto.Version is a number.", "A string, Identity's ConcurrencyStamp; CategoryDto also has MaxLength on its members.", "Shared/Features/Identity/Dtos/UserDto.cs")
        ],
        [3] =
        [
            new("[AuthorizedApi] makes an action require sign-in.", "It only has the client check its token's expiry; MapControllers().RequireAuthorization() requires sign-in.", "Server.Api/Program.Middlewares.cs"),
            new("$top, $search and $count work.", "$top is capped at 100 (more is a 400), $search is ignored, $count isn't supported.", "Server.Api/Program.Services.cs"),
            new("Routes are api/[controller]/[action].", "api/v{v:apiVersion}/… with [ApiVersion(1)], so addresses start with api/v1/.", "Server.Api/Features/Categories/CategoryController.cs"),
            new("Soft-deleted records are filtered out.", "There is no soft delete; the tenant query filter is what's there.", "Server.Api/Infrastructure/Data/AppDbContext.cs"),
            new("The products query is an INNER JOIN with TOP.", "A LEFT JOIN, as ProductDto's CategoryId is nullable.", "Shared/Features/Products/ProductDto.cs"),
            new("A GetMyTodos example.", "It doesn't exist; UserController.GetUserSessions is the real one.", "Server.Api/Features/Identity/UserController.cs"),
            new("AppControllerBase gives the guide's services.", "Also TimeProvider, and TenantProvider with multi-tenancy.", "Server.Api/Infrastructure/Controllers/AppControllerBase.cs"),
            new("Query parameters are added to the url by themselves.", "The interfaces use {?name} url templates.", "Shared/Features/*/I...Controller.cs")
        ],
        [4] =
        [
            new("A failed job retries three times.", "Up to four runs, 30 s apart, then it is deleted, never left as failed.", "Server.Api/Infrastructure/Services/EmailServiceJobsRunner.cs"),
            new("Jobs are kept in the database.", "In Redis, the app's database (jobs schema) or an isolated SQLite file, by option and setting.", "Server.Api/Program.Services.cs"),
            new("OnBeforeInternalNavigation blocks a refresh.", "The browser asks \"Leave site?\" only with ConfirmExternalNavigation=\"true\".", "Client.Core/.../SignOutConfirmDialog.razor"),
            new("EditProductPage uses NavigationLock.", "It doesn't exist; SignOutConfirmDialog does.", "Client.Core/.../SignOutConfirmDialog.razor"),
            new("The handler is ServerExceptionHandler.", "ApiServerExceptionHandler.", "Server.Api/Infrastructure/Services/ApiServerExceptionHandler.cs")
        ],
        [5] =
        [
            new("bit translate translates the files.", "It fills in missing keys only, so reworded English stays stale; it drops removed keys, and with no key it only checks.", "src/Cli/Bit.Cli/Commands/TranslateCommand.cs"),
            new("The project ships Persian and Swedish.", "Ten languages besides English, and BitBlazorUIStrings is a fourth family of texts.", "Shared/Resources"),
            new("bit translate has an AzureOpenAI section.", "Any OpenAI-compatible Endpoint; ChatOptions is optional and not in the file.", "Bit.ResxTranslator.json"),
            new("ExceptionDelegatingHandler injects its localizer and catches HttpRequestException.", "A primary constructor, and it checks status codes.", "Client.Core/.../ExceptionDelegatingHandler.cs"),
            new("The guide's message texts.", "\"Duplicate category {0}\" and \"User is locked out. Try again in {0}\".", "Shared/Resources/AppStrings.resx")
        ],
        [6] =
        [
            new("\"Cannot delete a category with products\" is a DomainLogicException.", "A BadRequestException; an api throwing DomainLogicException answers 500.", "Server.Api/Features/Categories/CategoryController.cs"),
            new("Known errors show a snack bar.", "Only TransientException and UnauthorizedException; the rest get a message box.", "Client.Core/.../ClientExceptionHandlerBase.cs"),
            new("TransientException is logged as a warning.", "It is known, so Error; only unknown transient failures and BadHttpRequestException are warnings.", "Server.Api/.../ApiServerExceptionHandler.cs"),
            new("A timed-out call shows an error.", "It becomes a TransientException around a cancellation, neither logged nor shown.", "Client.Core/.../ClientExceptionHandlerBase.cs"),
            new("SignInPanel reads TryAgainIn.", "Only a comment there; ElevatedAccessModal reads it.", "Client.Core/.../SignInPanel.razor.cs"),
            new("MauiExceptionHandler calls Crashlytics.", "No such call; the board shows it as an example.", "Client.Maui/.../MauiExceptionHandler.cs"),
            new("The error texts.", "\"Unknown error has occurred\", \"Unable to connect to server.\", \"Oops, something went wrong...\".", "Shared/Resources/AppStrings.resx"),
            new("traceId is its own value.", "HttpContext.TraceIdentifier, the same as the Request-Id header.", "Server.Api/.../ApiServerExceptionHandler.cs"),
            new("WebServerExceptionHandler picks a status.", "500 for any exception that isn't a RestException.", "Server.Web/.../WebServerExceptionHandler.cs")
        ],
        [7] =
        [
            new("Claims are read at sign-in.", "Read again at every refresh.", "Server.Api/Features/Identity/IdentityController.cs"),
            new("Lockout backs off.", "Identity's defaults, 5 tries and 5 minutes, no backoff; Identity:Lockout changes it.", "Server.Api/appsettings.json"),
            new("Three policies.", "Four, with TFA_ENABLED.", "Shared/.../AuthPolicies.cs"),
            new("The controller sets entityToAdd.TenantId.", "AppDbContext stamps TenantId on insert.", "Server.Api/Infrastructure/Data/AppDbContext.cs"),
            new("Elevated access, then the PIN.", "The PIN is asked first.", "Client.Core/.../ElevatedAccessModal.razor.cs"),
            new("A 10:00 / 10:05 code example.", "Codes last 2 minutes, and the resend limit rules the example out.", "Server.Api/appsettings.json"),
            new("The t-admin cap of -1 is for every tenant.", "Seeded only for the default tenant.", "Server.Api/Features/Identity/Configurations/RoleClaimConfiguration.cs"),
            new("The store-admin realm user comes with multi-tenancy.", "It's there either way.", "Server.AppHost/Infrastructure/Realms"),
            new("A sub-domain picks the tenant.", "Only when the host has more than two labels.", "Server.Api/Features/Identity/Services/TenantProvider.cs"),
            new("TenantProvider lives elsewhere.", "In Features/Identity/Services.", "Server.Api/Features/Identity/Services"),
            new("OAuthResource has three fields.", "Four, with GrantPolicies.", "Server.Api/Features/Identity/OAuth"),
            new("The username tab is commented out.", "Only in SignUpPage.", "Client.Core/.../SignUpPage.razor"),
            new("The realm README says it imports on the first run only.", "It doesn't say so.", "Server.AppHost/Infrastructure/Realms/README.md"),
            new("IgnoreQueryFilters is used in one place.", "Also in DevMcpQueryTools.", "Server.Api/Infrastructure/DevMcp/DevMcpQueryTools.cs")
        ],
        [8] =
        [
            new("AppComponentBase's handler is IExceptionHandler.", "ClientExceptionHandlerBase; it seals OnInitialized and the rest, and has Abort().", "Client.Core/Components/AppComponentBase.cs"),
            new("AppPageBase checks the culture in OnAfterRenderAsync.", "In OnParamsSetAsync, skipped while pre-rendering; an unknown culture goes to NotFound.", "Client.Core/Components/AppPageBase.cs"),
            new("ProductsPage loads through productsProvider in OnInitAsync.", "Through the grid's OnRead=\"LoadProducts\".", "Client.Core/.../ProductsPage.razor.cs"),
            new("ProductsPage styles thead, td and .bitdatagrid-paginator.", "It doesn't; styling those is now \"never\".", "Client.Core/.../ProductsPage.razor.scss"),
            new("app.scss sets \"Segoe UI\".", "$bit-typography-font-family.", "Client.Core/Styles/app.scss"),
            new("CategoriesPage's SCSS sets background colors.", "It doesn't any more.", "Client.Core/.../CategoriesPage.razor.scss"),
            new("MAUI's AboutPage shows BitText lines and AppInfo.Current.Name.", "AppInfoCard with AppInfo.Name and the telemetry context.", "Client.Maui/.../AboutPage.razor"),
            new("The bottom bar shows on phones.", "Below 960px; About only without the Admin module and to-dos.", "Client.Core/Components/Layout/NavBar.razor.scss"),
            new("BitNavLink.", "Doesn't exist in the project.", "Client.Core")
        ],
        [9] =
        [
            new("Server.Web gets the api's services.", "Only when the api is Integrated.", "Server.Web/Program.Services.cs"),
            new("No Server.Shared layer.", "AddServerSharedServices is a layer both servers run, and it calls the Shared layer again.", "Server.Shared"),
            new("Client.Web's services reach Server.Web.", "Only AddClientWebProjectServices does; ConfigureServices runs only in the browser.", "Client.Web/Program.Services.cs"),
            new("SharedSettings is bound by hand.", "Read through IOptions; the shared layer also registers JSON options and telemetry.", "Shared/.../IServiceCollectionExtensions.cs"),
            new("AddSessioned is for any app.", "Internal to Client.Core, with three overloads.", "Client.Core/.../IClientCoreServiceCollectionExtensions.cs"),
            new("A FeedbackService on IFeedbackController.", "Neither exists; StatusPageService is the real example.", "Client.Core/.../StatusPageService.cs"),
            new("IosPushNotificationService.", "iOSPushNotificationService.", "Client.Maui/Platforms/iOS")
        ],
        [10] =
        [
            new("Shared settings go in Shared/appsettings.json.", "Those files ship inside the browser and native apps: never a secret there.", "Shared/appsettings.json"),
            new("The files are the top of the order.", "User secrets (Development), environment variables and the command line sit above them.", "Server.Api/Program.cs"),
            new("Server.Web reads its own files.", "It also reads Client.Web's (AddClientConfigurations).", "Server.Web/Program.cs"),
            new("Inject IOptionsSnapshot<ServerApiSettings>.", "Inject the settings class, bound once; controllers have AppSettings.", "Server.Api/.../AppControllerBase.cs"),
            new("Android needs a 10.0.2.2 override.", "GetServerAddress() swaps localhost itself in Development.", "Client.Core/.../IConfigurationExtensions.cs"),
            new("AppEnvironment is set at build time.", "The servers and the browser app reset it from ASP.NET Core's environment.", "Shared/.../AppEnvironment.cs"),
            new("Comment keys are never bound.", "ConnectionStrings binds to a dictionary, so its comment keys become unused entries.", "Server.Api/appsettings.json"),
            new("WebAppUrl is MAUI-only.", "Client.Windows and ClientCoreSettings have it too.", "Client.Windows/appsettings.json"),
            new("One LogLevel section.", "Each logger's own LogLevel overrides Logging:LogLevel.", "Server.Api/appsettings.json")
        ],
        [11] =
        [
            new("App.ts has getTimeZone, called by GetTimeZone.", "Neither exists; the board uses App.tryUpdatePwa.", "Client.Core/Scripts/App.ts"),
            new("Components use @inject, @code and no WrapHandled.", "The project's way: AppComponentBase's JSRuntime, a code-behind and WrapHandled.", "AGENTS.md"),
            new("IJSRuntimeExtensions are extension methods.", "A C# 14 extension(IJSRuntime) block.", "Client.Core/.../IJSRuntimeExtensions.cs"),
            new("InstallNodejsDependencies (snippet).", "It has Inputs and Outputs.", "Client.Core/Boilerplate.Client.Core.csproj"),
            new("sass 1.102.0.", "1.108.2.", "Client.Core/package.json"),
            new("Install @types/uuid.", "uuid ships its own types; @types/uuid is a deprecated stub.", "npm")
        ],
        [12] =
        [
            new("?no-prerender forces WebAssembly.", "It keeps the configured mode.", "Server.Web/Components/App.razor"),
            new("Three Blazor modes.", "BlazorSsr is a fourth.", "Server.Api/appsettings.json (WebAppRender)"),
            new("Push always.", "Only with the push notification option.", ".template.config/template.json"),
            new("The tap handler opens the url.", "It first navigates an open app window, and follows only addresses inside the app.", "Client.Web/wwwroot/service-worker.js"),
            new("Background sync.", "Nothing in the project sets it up.", "Client.Web/wwwroot/service-worker.js"),
            new("BelemetryInitializer is in index.html.", "In Client.Core's Routes.razor.", "Client.Core/Components/Routes.razor"),
            new("Hybrid apps load blazor.webview.js.", "bit.blazor.webview.es2019.js, with no service worker.", "Client.Maui/wwwroot/index.html"),
            new("The worker skips PDF.js files.", "It skips none.", "Client.Web/wwwroot/service-worker.published.js"),
            new("assetsExclude (list).", "Also staticwebapp.config.json and _headers; the lists differ by host.", "Client.Web/wwwroot/service-worker.published.js"),
            new("Dark theme-color #1A1A1A.", "#131313, the theme's own.", "Server.Web/Components/App.razor")
        ],
        [13] =
        [
            new("Every SignalR connection is checked.", "Only negotiate carries the headers; with Redis negotiation is skipped, so the hub isn't checked.", "Client.Core/.../AppHubConnection.cs"),
            new("Bad headers are refused.", "Missing or unreadable headers pass; it runs after CORS, before authentication.", "Server.Api/.../ForceUpdateMiddleware.cs"),
            new("No minimum, no refusal.", "An app whose major version is behind the server's is refused; Linux has no setting.", "Server.Api/.../ForceUpdateMiddleware.cs"),
            new("The headers are set on every request.", "One already present is kept; external calls lose X-Origin.", "Client.Core/.../RequestHeadersDelegatingHandler.cs"),
            new("The message uses AutoDismiss=\"false\".", "Persistent and Error(title, body).", "Client.Core/Components/Layout/ForceUpdateSnackBar.razor"),
            new("Windows calls ApplyUpdatesAndRestart(...).", "One update at a time; ApplyUpdatesAndRestart(updateInfo); without FilesUrl it returns silently.", "Client.Windows/.../WindowsAppUpdateService.cs")
        ],
        [14] =
        [
            new("The client's memory cache is one user's, this session.", "Shared across users, keyed by who is signed in.", "Client.Core/.../CacheDelegatingHandler.cs"),
            new("A signed-in caller loses only the shared layers.", "Also the browser and memory caches, unless the endpoint is UserAgnostic.", "Server.Shared/.../AppResponseCachePolicy.cs"),
            new("Culture varies the output cache.", "Only for Blazor pages, not apis; by Culture|UICulture.", "Server.Shared/.../AppResponseCachePolicy.cs"),
            new("Pre-rendered pages aren't cached.", "The rules are crawler and Lighthouse pages, and urls with no culture.", "Server.Shared/.../AppResponseCachePolicy.cs"),
            new("Redis in every project.", "Only with the redis option; otherwise jobs go through EF Core and locks are files.", "Server.Api/Program.Services.cs"),
            new("ResponseCacheService (excerpt).", "It now goes through PurgeCacheTags.", "Server.Api/Infrastructure/Services/ResponseCacheService.cs")
        ],
        [15] =
        [
            new("Logs and traces are sent only after consent.", "Errors, logs, traces and metrics always; only Analytics waits for consent.", "Client.Core/Infrastructure/Services/ConsentService.cs"),
            new("The cached health checks (list).", "fileStorage and sms are cached 30 s too; keycloak isn't.", "Server.Api/.../HealthChecks"),
            new("Every check is always there.", "reCaptcha, push, SignalR, the AI checks and the Compose dashboard each follow an option.", ".template.config/template.json")
        ],
        [16] =
        [
            new("The switch to a new version takes a few seconds.", "No downtime: new containers start beside the old, which stop once every new one is healthy.", ".github/workflows/cd-template.yml")
        ],
        [17] =
        [
            new("dotnet test --logger \"console;verbosity=detailed\".", "Microsoft.Testing.Platform takes --output Detailed.", "global.json"),
            new("Tests run in parallel.", "Three at a time, but AppPageTest is [DoNotParallelize], so UI tests run one by one.", "Tests/MSTestSettings.cs, Tests/Infrastructure/AppPageTest.cs"),
            new("A failed UI test's video is kept.", "Only when the last attempt fails.", "Tests/.../PlaywrightVideoRecordingExtensions.cs"),
            new("new AppTestServer() and GetByPlaceholder().FillAsync.", "new AppTestServer(Context), SignInPanelUtils.FillCredentials and Retry(2).", "Tests/Features/Identity/UITests.cs"),
            new("Aspire starts SQL Server, mail and S3.", "Whatever the options add; SQLite is a file, not a container.", "Server.AppHost/Program.cs"),
            new("A test replaces IExampleService.", "It doesn't exist; a commented TimeProvider replacement does.", "Tests/Features/Identity/IntegrationTests.cs"),
            new("Test storage is one Dictionary.", "A temporary and a persistent store.", "Tests/Infrastructure/Services/TestStorageService.cs"),
            new("Seed data is in OnModelCreating.", "HasData in UserConfiguration.cs, applied by migrations.", "Server.Api/.../UserConfiguration.cs"),
            new("GenerateServerUrl().", "GenerateServerUrl(\"localhost\"), a free port in 20000-32767.", "Tests/Infrastructure/AppTestServer.cs")
        ],
        [18] =
        [
            new("ai-dlc asks approval before any code.", "Only the full track; the short track starts with a failing test.", ".github/agents/ai-dlc.agent.md"),
            new("dependency-update moves every package.", "Not Bit.* or what the template brought; those move with template-diff, bar security fixes.", ".github/agents/dependency-update.agent.md"),
            new("template-diff upgrades or adds features.", "It also removes an option the project has.", ".claude/skills/template-diff/SKILL.md"),
            new("Each description says when to use it.", "Most canonical ones don't; the stubs carry \"Use when\".", ".github/agents/*.agent.md"),
            new("workbench designs pages.", "It is also the Progress page for long tasks.", ".github/agents/workbench.agent.md")
        ],
        [19] =
        [
            new("The SDK is 10.0.100.", "11.0.100; 10.0.100 only with the net10.0 option.", "global.json"),
            new("Backend CD isn't ready for Aspire.", "With Aspire it builds images to GHCR and deploys them on a self-hosted runner.", ".github/workflows/cd-template.yml"),
            new("CD builds the macOS app.", "No macOS job; the Windows, Android and iOS jobs are off.", ".github/workflows/cd-template.yml"),
            new("cd-template.yml is a template to copy.", "The reusable deployment both CD workflows call.", ".github/workflows/cd-template.yml"),
            new("Git ignores every *.js.", "Only the generated scripts; also signing keys and aspire-output/.", ".gitignore"),
            new("mcp.json holds bitfabric-public.", "Also dev-mcp-test, dev-mcp-production, bitfabric, aspire and playwright.", ".vscode/mcp.json"),
            new("The translator uses gpt-4.1-mini on Azure.", "gpt-6-luna on api.openai.com/v1, the key in OpenAI__ApiKey.", "Bit.ResxTranslator.json"),
            new("bit translate creates the files.", "It fills in missing translations and keeps the rest.", "src/Cli/Bit.Cli/Commands/TranslateCommand.cs"),
            new("Update MainActivity \"if needed\" for a language.", "Its DataPathPrefixes must change.", "Client.Maui/Platforms/Android/MainActivity.cs"),
            new("Server.Api's build reads bit.json.", "Server.Shared's does.", "Server.Shared/Boilerplate.Server.Shared.csproj"),
            new("The package versions (samples).", "Newer: WebAssembly 11.0.0, Hangfire 1.8.25, Mapperly 4.3.1.", "src/Directory.Packages.props"),
            new("Web.slnf's projects.", "It filters the slnx and also loads LandingPage and Workbench.", "Boilerplate.Web.slnf"),
            new("VS Code compiles SASS live.", "No such setting.", ".vscode/settings.json"),
            new("Four recommended extensions.", "Also Claude Code, EditorConfig and Aspire.", ".vscode/extensions.json"),
            new("The build constants (list).", "Also Mac, InvariantGlobalization and a DebugBlazorServer configuration.", "src/Directory.Build.props")
        ],
        [20] =
        [
            new("Deploys to Azure, Kubernetes or Compose.", "Only Docker Compose; the others need packages the project lacks.", "Server.AppHost/Program.cs"),
            new("Without Docker, Server.Web starts as usual.", "With a server database or Redis, WaitFor holds it back.", "Server.AppHost/Program.cs"),
            new("Keys rustfs-accessKey and rustfs-secretKey.", "s3-accessKey and s3-secretKey; each database has its own.", "Server.AppHost/appsettings.Development.json"),
            new("Keycloak is always added.", "Only in run mode, like the embeddings container.", "Server.AppHost/Program.cs"),
            new("The database, Redis and Keycloak keep data in volumes.", "redis-cache has none; SQLite is a file in the temp folder.", "Server.AppHost/.../IDistributedApplicationBuilderExtensions.cs"),
            new("serverWebProject.WithReference(sqlDatabase).", "serverApiProject with a standalone api.", "Server.AppHost/Program.cs"),
            new("The packages (list).", "Also Aspire.Hosting.Docker, and MySqlConnector with MySQL.", "Server.AppHost/Boilerplate.Server.AppHost.csproj")
        ],
        [21] =
        [
            new("Version 1.7.3 becomes 10703.", "1007003; the build stops on a fourth part, a suffix or a part over 999.", "Client.Maui/Boilerplate.Client.Maui.csproj"),
            new("<Version> is in the MAUI project.", "In src/Directory.Build.props.", "src/Directory.Build.props"),
            new("Storage is Preferences and a temp store.", "Tokens go to SecureStorage, cleared on the first start after an install.", "Client.Maui/.../MauiStorageService.cs"),
            new("Intent.ActionView is in Categories.", "Only CategoryDefault and CategoryBrowsable.", "Client.Maui/Platforms/Android/MainActivity.cs"),
            new("AddClientConfigurations comes after UseSentry.", "Before the chain.", "Client.Maui/MauiProgram.cs")
        ],
        [22] =
        [
            new("RequestPush with no filter reaches everyone.", "It sends to 100 random devices.", "Server.Api/.../PushNotificationService.cs"),
            new("Profile updates go to Clients.User(userId).", "Clients.Clients with the user's other sessions; nothing uses Clients.User.", "Server.Api/Features/Identity/UserController.cs"),
            new("A persistent message reaches later subscribers.", "Kept only if no handler got it, given to the first later one, then removed.", "Client.Core/.../PubSubService.cs"),
            new("DASHBOARD_DATA_CHANGED is always there.", "Only with Admin; with multi-tenancy it goes to the tenant's group.", "Shared/.../SharedAppMessages.cs"),
            new("Push subscribes at sign-in.", "Only once the user turns the switch on, behind a lock.", "Client.Core/.../PushNotificationServiceBase.cs"),
            new("PropagateAuthState (excerpt).", "IsTheSame and Abort; push and UpdateUserSession run side by side.", "Client.Core/.../AppClientCoordinator.cs"),
            new("SHOW_MESSAGE calls ShowNotificationOrSnack.", "A Butil notification, or a snack bar that returns data is null.", "Client.Core/.../AppClientCoordinator.cs"),
            new("THEME_CHANGED carries a string.", "An AppThemeType.", "Client.Core/.../ThemeService.cs"),
            new("Publish(PROFILE_UPDATED, user, persistent: true).", "Nothing does; SnackBarService's SHOW_SNACK is the real one.", "Client.Core/.../SnackBarService.cs")
        ],
        [23] =
        [
            new("Authorization is reduced to its scheme.", "The scheme plus the token's first and last 10 characters.", "Server.Api/Features/Diagnostic/ServerDiagnosticService.cs"),
            new("Every other header is shown as it arrived.", "Seven more credential headers are redacted.", "Server.Api/Features/Diagnostic/ServerDiagnosticService.cs"),
            new("The telemetry context has the server's address.", "It doesn't; that's in the report's Deployment section.", "Client.Core/.../ITelemetryContext.cs")
        ],
        [24] =
        [
            new("Trusted origins: localhost and 127.0.0.1.", "Also 0.0.0.0 and 0.0.0.1; a WebAppUrl origin only when it's the server's own.", "Server.Shared/ServerSharedSettings.cs"),
            new("The local server has no authentication.", "A per-process SessionToken, and a one-time nonce on ExternalSignInCallback.", "Client.Maui/.../MauiLocalHttpServer.cs"),
            new("Windows registers no IExternalNavigationService.", "It registers WindowsExternalNavigationService.", "Client.Windows/Program.Services.cs"),
            new("Sign-in and the 2FA code are two paths.", "One flow: RequiresTwoFactor, then the same assertion with TfaCode.", "Client.Core/.../SignInPanel.razor.cs"),
            new("Options go in a distributed cache.", "FusionCache, distributed only with the redis option.", "Server.Api/.../WebApplicationBuilderExtensions.cs"),
            new("Routes are /api/User and /api/Identity.", "api/v1/User and api/v1/Identity.", "Shared/.../IUserController.cs"),
            new("The credential's Id is a plain byte[].", "required, with User, UserHandle, the attestation fields and AaGuid.", "Server.Api/.../WebAuthnCredential.cs")
        ],
        [25] =
        [
            new("Embeddings are skipped on write in Development.", "Whenever the flag is off, in every environment; only the search fallback is Development's.", "Server.Api/Features/Products/ProductEmbeddingService.cs"),
            new("Search returns IQueryable with HandleNullPropagation.", "SearchProducts returns a PagedResponse, ignores $orderby, $top and $skip, and pages after counting.", "Server.Api/Features/Products/ProductController.cs"),
            new("With no generator configured…", "A generator is always registered: the endpoint ships as localhost:7000.", "Server.Api/appsettings.json"),
            new("Search works across languages.", "The local model, bge-small-en-v1.5, is English only.", "Server.Api/appsettings.json"),
            new("SqlVector<float> and VectorDistance.", "On PostgreSQL, Pgvector.Vector and CosineDistance.", "Server.Api/Features/Products/Product.cs"),
            new("The fallback is Like(p.Name, searchQuery).", "$\"%{searchQuery}%\", so names that contain the words.", "Server.Api/Features/Products/ProductEmbeddingService.cs"),
            new("DiskANN's example uses Pgvector.Vector.", "That fits PostgreSQL only; SQL Server has its own index.", "Server.Api/Features/Products/Product.cs")
        ],
        [26] =
        [
            new("Run it with dotnet watch, never from Aspire.", "The app host adds it with WithExplicitStart, Mailpit and OTLP: start it in the dashboard.", "Server.AppHost/Program.cs"),
            new("Any address not in TrustedOrigins gets a 400.", "Only the endpoints that build a link: waitlist, sitemap, robots, llms, QR code. Pages still load.", "LandingPage.Server/.../HttpContextExtensions.cs"),
            new("The template's CD adds LANDING_PAGE_ADDRESS on its own.", "Only with aspire; without it the CD deploys no landing page.", ".github/workflows/cd-template.yml"),
            new("Pages are cached for ten minutes.", "Browsers ask again on each visit; only a CDN keeps a page ten minutes.", "LandingPage.Server/.../WebApplicationExtensions.cs"),
            new("BlazorMode is WebAssembly, always prerendered.", "Development runs on Blazor Server.", "LandingPage.Server/appsettings.Development.json"),
            new("Brotli and Gzip, plus Zstandard on .NET 11.", "Only outside Development; Zstandard only in a net11.0 project.", "LandingPage.Server/Program.Middlewares.cs, Program.Services.cs"),
            new("/download sends each phone to its store.", "A ComingSoon platform, or one without a link, goes back to #download; never cached.", "LandingPage.Server/Features/Download/DownloadEndpoints.cs"),
            new("Once launched, store badges replace the waitlist.", "A Staged sample shows both; each sample's markup decides.", "LandingPage.Client/.../LandingSite.cs"),
            new("It references none of the app's projects.", "True, but its build copies the fonts, favicon and icon from them.", "LandingPage.Client/Boilerplate.LandingPage.Client.csproj (CopyAppAssets)"),
            new("Errors go to Azure Monitor.", "With sentry, to Sentry:Dsn too.", "LandingPage.Client/.../IServiceCollectionExtensions.cs")
        ]
    };

    public static readonly BoardSource[] Sources =
    [
        new("bitfoundation/bitfabric#353, branch yasmoradi/352/docs-boards", "https://github.com/bitfoundation/bitfabric/pull/353", ReadOn),
        new($"The template's code on that branch, at {Commit}: each defect's file and line"),
        new("Each guide agent's report, guides 02 to 26"),
        new("Guide 01, compared with the code by hand: git show origin/main:src/Boilerplate/Bit.Boilerplate/.docs/01- Entity Framework Core.md"),
        new("Bit.Butil 11.1.0-pre-01, modules/notification.js: Show without click handling"),
        new("Bit.BevTools.Loader 11.1.0-pre-01: BevToolsLoaderOptions.AdditionalAssemblies")
    ];
}
