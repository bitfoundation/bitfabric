//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ProjectFiles;

/// <summary>
/// The files at the project's root and the two build files in src, stop by stop, read from each file a stop points at,
/// in the template's conditions of what each part describes.
/// </summary>
public static class ProjectFilesTourFacts
{
    public static readonly GuideStop Style = new("style", "Code style", BitIconName.Code, ".editorconfig: one code style for everyone",
        "Every editor and IDE formats the code the same way, and the build checks the formatting.",
        [
            new GuideText("`.editorconfig` holds the style every editor and IDE applies as you type: 4 spaces, UTF-8, LF line endings, no trailing whitespace and a final newline in every file (Markdown keeps its trailing spaces, which are line breaks there)."),
            new GuideCode(ProjectFilesFacts.EditorConfigAll),
            new GuideText("Its C# part asks for file-scoped namespaces, `var`, braces on their own lines (before `else`, `catch` and `finally` too), indented `switch` cases, spaces around operators, pattern matching, throw expressions and PascalCase constants. Most are suggestions the IDE shows; a few rules are errors that fail the build:"),
            new GuideCode(ProjectFilesFacts.EditorConfigCs),
            new GuideList(
                "`NonAsyncEFCoreMethodsUsageAnalyzer`, from `Bit.CodeAnalyzers`, which every project references: a synchronous EF Core call, such as `ToList()` or `SaveChanges()`, where an async one exists.",
                "Most of MSTest's own rules: an assert that can't say what broke, or a test that passes without checking anything."),
            new GuideText("`Directory.Build.props` also lists `IDE0161`, the rule for file-scoped namespaces, in its `WarningsAsErrors` (stop 4)."),
            new GuideText("`.gitattributes` makes git store every text file with LF too, so a Windows checkout doesn't turn them to CRLF; only `.bat` and `.cmd` keep CRLF, which `cmd.exe` needs. `settings.VisualStudio.json` has Visual Studio save files as UTF-8 without a BOM (stop 8)."),
            new GuideCode(ProjectFilesFacts.GitAttributes),
            new GuideCallout(true, "The formatting is checked, not only suggested", "CI runs `dotnet format whitespace --folder . --verify-no-changes`, and so does `bit check`: a file with CRLF line endings, tabs or trailing spaces fails it. `bit check --fix` formats them."),
            new GuideText("`spelling_exclusion_path` points Visual Studio's spell checker at `vs-spell.dic`, a word per line, so `Blazor`, `Mapperly`, `Hangfire`, `odata`, `webauthn`, `totp`, `resx`, `slnx`, `appsettings` and the project's other terms aren't flagged. Add a word there when the spell checker flags a term of yours.")
        ],
        new("crlf", "You edited a few files on Windows in an editor that ignores .editorconfig. The build passes, CI fails. Why?",
        [
            new("format", "Their whitespace no longer matches .editorconfig, and CI checks it", true, "CI runs dotnet format whitespace --verify-no-changes; bit check --fix rewrites the files before you push."),
            new("analyzers", "An analyzer rule turned into an error on CI only", false, "The analyzers run the same on your machine and on CI; a rule that fails there fails your build too."),
            new("sdk", "CI builds with another .NET SDK", false, "global.json pins the SDK for both (next stop); the build itself passed.")
        ]));

    public static readonly GuideStop Sdk = new("sdk", "SDK", BitIconName.Settings, "global.json: the .NET SDK and the test runner",
        "Every machine and every CI run builds with the same .NET SDK, and runs the tests on Microsoft.Testing.Platform.",
        [
            new GuideCode(ProjectFilesFacts.GlobalJson),
            new GuideList(
                "`version` is the lowest SDK the project builds with.",
                "`rollForward: latestFeature` lets a newer feature band or patch of the same major and minor version build it, so a teammate with a newer SDK of that version doesn't need to install this exact one; an older SDK, or another major version, is refused.",
                "`test.runner` runs `dotnet test` on Microsoft.Testing.Platform, the runner MSTest 4 is built on, rather than VSTest. `dotnet.config` names the same runner."),
            new GuideText("That keeps a build on one machine the same as on another and on CI, instead of \"it works on my machine\". The SDK is moved by the template-diff skill, which upgrades the project to another .NET version, and by the dependency-update skill for a newer SDK of the same one.")
        ],
        new("roll", "A teammate has a newer SDK of the same .NET version than global.json names, and not the exact one. What happens?",
        [
            new("builds", "It builds with theirs", true, "latestFeature rolls forward to a newer feature band or patch of the same major and minor version."),
            new("refused", "dotnet refuses until they install the exact version", false, "That's rollForward: disable; latestFeature accepts a newer one."),
            new("major", "It builds with whatever SDK is newest, even a later .NET", false, "latestFeature stays within the same major and minor version.")
        ]));

    public static readonly GuideStop Solutions = new("solutions", "Solutions", BitIconName.Stack, "Solutions: the whole project or only the web",
        "Boilerplate.slnx loads every project; Boilerplate.Web.slnf only what the web needs, so it opens and builds faster.",
        [
            new GuideText("`Boilerplate.slnx` is the solution, in the XML format of current Visual Studio and the dotnet CLI: short, readable, and easy to merge. Besides the projects, its solution folders hold the root files this board shows, the guides, the skills, the workflows and `specs/`. A project `dotnet new` makes also has `Boilerplate.sln`, the same solution in the older format; `bit new` deletes it, keeping only the `.slnx`."),
            new GuideText("`Boilerplate.Web.slnf` is a solution filter over the `.slnx`: it leaves out the native apps, `Client.Maui` (the .NET MAUI app for Android, iOS, macOS and Windows), `Client.Windows` (the Windows app) and `Client.Linux` (the Linux app), which are heavy to load and build. VS Code opens it by default (stop 8); open it in Visual Studio too unless you work on a native app."),
            new GuideVisual(ProjectFilesVisuals.Solutions),
            new GuideText("The `.slnx` also has a third configuration, `DebugBlazorServer`, beside Debug and Release: it builds only what the server needs and runs the app as Blazor Server, for the fastest build while you work on the UI (the Blazor modes board, `/boards/blazor-modes-pwa`).")
        ],
        new("slow", "You only work on the web app, and Visual Studio takes minutes to load and build the solution. What do you do?",
        [
            new("slnf", "Open Boilerplate.Web.slnf instead", true, "It loads every project but the native apps, which make the load and the build slow."),
            new("unload", "Delete the native apps from the .slnx", false, "The .slnx is the team's; the filter gives you the same without changing it."),
            new("sln", "Open Boilerplate.sln instead", false, "It's the same solution in the older format, with the same projects.")
        ]));

    public static readonly GuideStop Build = new("build", "Build settings", BitIconName.Build, "Directory.Build.props: settings for every project",
        "MSBuild applies src/Directory.Build.props to every project under src, so a setting is written once.",
        [
            new GuideText("Every project under `src` reads `src/Directory.Build.props` before its own `.csproj`, so what all projects share lives there: nullable reference types, implicit usings, the XML documentation file, central package versions (next stop), the warnings turned off and the ones turned into errors."),
            new GuideCode(ProjectFilesFacts.BuildPropsCommon),
            new GuideCallout(false, "The app's version is here", "`Version` is the version of every app the project ships: the server, the web app and the native apps, whose `ApplicationDisplayVersion`, the version the stores show, follows it. Raise it here, once, for a release; Production deploys from a tag that names it (the CI/CD board, `/boards/ci-cd`)."),
            new GuideText("It also defines the constants you test with C#'s preprocessor directives: the environment, the configuration, the platform. A Release build is for Production and a Debug one for Development, unless the build names another environment, as the Test deployment does with `-p:Environment=Test`."),
            new GuideCode(ProjectFilesFacts.BuildPropsConstants),
            new GuideTable(["Constant", "Defined when"],
            [
                ["`DEBUG`", "any Debug configuration, `DebugBlazorServer` included"],
                ["`Development`, `Test`, `Staging`, `Production`", "the build's environment: Development in Debug, Production in Release, or the one `-p:Environment=` names"],
                ["`Debug`, `Release`, `DebugBlazorServer`", "the configuration's own name"],
                ["`Android`, `iOS`, `Windows`, `Mac`", "the target framework is that platform's, as in the .NET MAUI and Windows apps"],
                ["`Linux`", "the Linux app: `Boilerplate.Client.Linux.csproj` defines it itself, as its target framework is plain `net11.0`"],
                ["`InvariantGlobalization`", "the build is published with `-p:InvariantGlobalization=true`"]
            ]),
            new GuideText("`AppEnvironment` (`src/Shared/Infrastructure/Services/AppEnvironment.cs`) turns the environment constant into `AppEnvironment.IsDevelopment()`, `IsTest()`, `IsProduction()` and the rest, which read the same on the server and in every app: use them rather than the constant wherever the code doesn't need to be left out of a build."),
            new GuideText("Its `<Using>` items are global usings for every C# file, so a namespace listed there needs no `using` line. Every project also gets `Bit.CodeAnalyzers` (stop 1's rules) and `Bit.SourceGenerators`, which writes `[AutoInject]`'s code:"),
            new GuideCode(ProjectFilesFacts.BuildPropsUsings),
            new GuideText("Every property there can be changed for one build with `-p:`, as in `dotnet publish -c Release -p:InvariantGlobalization=true`.")
        ],
        new("production", "Code that must run only in Production checks the Production constant. Will it run on the Test deployment?",
        [
            new("no", "No: the Test build defines Test, not Production", true, "The Test deployment builds Release with -p:Environment=Test; only a build with no environment named becomes Production."),
            new("yes", "Yes: both are Release builds", false, "Release only picks Production when no environment is named; Test names its own."),
            new("runtime", "It depends on ASPNETCORE_ENVIRONMENT on the server", false, "A constant is fixed when the code compiles; nothing at run time changes it.")
        ]));

    public static readonly GuideStop Packages = new("packages", "Package versions", BitIconName.Package, "Directory.Packages.props: every version in one place",
        "Central Package Management: a .csproj names a package, and src/Directory.Packages.props names its version.",
        [
            new GuideText("With `ManagePackageVersionsCentrally` on (stop 4), a project only says which packages it uses:"),
            new GuideCode(ProjectFilesFacts.PackageReference),
            new GuideText("and `src/Directory.Packages.props` gives each its version, once for the whole solution:"),
            new GuideCode(ProjectFilesFacts.PackagesProps),
            new GuideList(
                "One version per package: two projects can't drift apart and conflict at run time.",
                "An update is one line, for every project that uses the package.",
                "Microsoft's packages follow the project's .NET version; the bit platform packages share one version, the template's."),
            new GuideCallout(true, "No Version on a PackageReference", "A `<PackageReference>` with its own `Version` fails the restore (NU1008). Add a new package's `<PackageVersion>` to `Directory.Packages.props`, then its `<PackageReference>` without a version to the project that uses it."),
            new GuideText("To update a package, change its version there and build. `bit outdated` lists the packages with a newer version, and the dependency-update skill moves them, skipping the versions `.github/dependency-holds.md` holds back on purpose.")
        ],
        new("nu1008", "You add <PackageReference Include=\"Humanizer\" Version=\"3.0.1\" /> to Client.Core and the restore fails. What's the fix?",
        [
            new("central", "Put its version in Directory.Packages.props and drop Version from the reference", true, "Central Package Management keeps versions out of the .csproj files; NU1008 says so.", IsCode: false),
            new("override", "Use VersionOverride instead of Version", false, "That works, but it's the drift the central file exists to prevent; keep one version for the solution."),
            new("off", "Turn ManagePackageVersionsCentrally off for Client.Core", false, "Then its versions drift from the other projects', the conflict the central file prevents.")
        ]));

    public static readonly GuideStop Clean = new("clean", "bit clean", BitIconName.Delete, "Clean.bat and Clean.sh: a build from scratch",
        "Both run bit clean on the project's folder, which deletes the build outputs so the next build starts from nothing.",
        [
            new GuideCode(ProjectFilesFacts.Clean),
            new GuideList(
                "On Windows, it first stops the apps that run from the project's folder, such as the app, its Aspire AppHost, or Node.js and Sass, which keep its files in use.",
                "It deletes the build folders: `bin`, `obj`, `node_modules`, `.vs`, `TestResults`, `artifacts` and the like.",
                "It deletes the CSS, JavaScript and source map files the build generates.",
                "It deletes the folders this leaves empty, and says how much it deleted."),
            new GuideCallout(false, "It deletes only what git ignores", "A file git tracks, like `service-worker.js`, or a new one you haven't added yet, stays, and so does `.env`. When an app such as an IDE still holds a file, it names the app: close it and run `bit clean` again."),
            new GuideText("Reach for it when the project won't build for no reason the code explains, such as a stale cache, before switching to a branch with a very different structure, or whenever you want a clean build. `bit setup` then restores and builds again:"),
            new GuideCode(new(ProjectFilesFacts.CleanBatFile, """
                bit clean    # in the project's folder; Clean.bat and ./Clean.sh do the same
                bit setup    # restores and builds again
                """, []))
        ],
        new("untracked", "You run bit clean with a new file, Notes.cs, that you haven't added to git yet. What happens to it?",
        [
            new("kept", "It stays", true, "bit clean deletes only what .gitignore ignores; an untracked file isn't ignored."),
            new("deleted", "It's deleted, like everything not committed", false, "That would be git clean; bit clean asks git which files it ignores, and deletes only those."),
            new("refuses", "bit clean refuses until it's committed", false, "It leaves the file alone and cleans the rest.")
        ]));

    public static readonly GuideStop Git = new("git", "Git", BitIconName.BranchFork, ".gitignore: what never reaches the repository",
        "Build outputs, generated files and machine secrets stay out of git; the build makes them again.",
        [
            new GuideTable(["Ignored", "Why"],
            [
                ["`bin/`, `obj/`, `artifacts/`, `*.cache`, `node_modules/`, `packages/`", "build outputs and downloaded packages"],
                ["`.vs/`, `.idea`, `*.user`, `*.suo`", "each IDE's and developer's own files"],
                ["every `*.css` and `*.map`, and the JavaScript in `Client.Core/Scripts` and `wwwroot/scripts`", "generated from SCSS and TypeScript on every build"],
                ["`*Resource.designer.cs`", "generated from the `.resx` files"],
                ["`*.mdf`, `*.ldf`, `App_Data`", "local databases and files"],
                ["`.env`, `google-services.json`, `*.keystore`, `*.pfx`, `*.p12`, `*.p8`", "keys and secrets, which live in GitHub secrets and user secrets"],
                ["`aspire-output/`, `.playwright-mcp/`", "what `aspire publish` and the agents' browser write"]
            ]),
            new GuideCode(ProjectFilesFacts.GitIgnore),
            new GuideText("`appsettings.Development.json` and the development `AppCertificate.key` are tracked on purpose: their values only work on a developer's machine, and the app refuses them anywhere else. `.gitleaks.toml` and `.github/secret_scanning.yml` tell secret scanners, such as gitleaks or GitHub's, that those files are expected."),
            new GuideText("`.gitattributes` keeps line endings LF in git (stop 1).")
        ],
        new("css", "Your pull request changed a page's .razor.scss, but its .razor.css isn't in the diff. What's wrong?",
        [
            new("nothing", "Nothing: the .css is generated on every build, and git ignores it", true, "Every machine and CI compile the SCSS themselves; committing the output would only conflict."),
            new("add", "You forgot to git add it", false, "It's ignored, so git won't list it; the SCSS is the source."),
            new("build", "The SCSS didn't compile", false, "A failed SCSS build fails the build itself; a missing .css in git is by design.")
        ]));

    public static readonly GuideStop Ides = new("ides", "IDEs", BitIconName.Devices3, "Visual Studio and VS Code: set up on open",
        "The project tells each IDE what to install, how to save, what to open and how to debug.",
        [
            new GuideText("`.vsconfig` lists what Visual Studio needs: the ASP.NET and web workload, the .NET MAUI workload, the Android SDK, and the ResX Manager extension for the `.resx` files. Opening the solution offers to install what's missing."),
            new GuideCode(ProjectFilesFacts.VsConfig),
            new GuideText("`settings.VisualStudio.json` holds Visual Studio's settings for this project: 4-space tabs and spaces in Razor and XML, UTF-8 without a BOM, hot reload on save and without the debugger, CSS hot reload, and GitHub Copilot's next edit suggestions, adaptive paste, planning and coding agent."),
            new GuideCode(ProjectFilesFacts.VsSettings),
            new GuideText("`.vscode/` does the same for VS Code:"),
            new GuideTable(["File", "What it does"],
            [
                ["`settings.json`", "LF and UTF-8 on save; `Boilerplate.Web.slnf` as the default solution; the tests' `.runsettings`; file nesting (`.razor.cs` and `.razor.scss` under their `.razor`, translations under their `.resx`, `CLAUDE.md` and `GEMINI.md` under `AGENTS.md`); Markdown opening as a preview; GitHub Copilot's permissions (next stop)"],
                ["`extensions.json`", "the extensions it recommends: C#, Claude Code, EditorConfig, Aspire, Dev Containers, the Blazor WebAssembly debugging companion and the .NET install tool"],
                ["`launch.json`", "two debug configurations, Server.Web and Server.Api: pick one in Run and Debug, then F5"],
                ["`tasks.json`", "Run the Android app, which runs `bit run android` from Terminal, Run Task (the .NET MAUI and Blazor Hybrid board, `/boards/maui-blazor-hybrid`)"],
                ["`mcp.json`", "the MCP servers for GitHub Copilot (next stop)"]
            ]),
            new GuideCode(ProjectFilesFacts.VsCodeSettings),
            new GuideCode(ProjectFilesFacts.VsCodeLaunch)
        ],
        new("debug", "In VS Code you want to debug the api on its own. What do you do?",
        [
            new("launch", "Pick C#: Boilerplate.Server.Api Debug in Run and Debug, then F5", true, "launch.json has a configuration for each of the two server projects."),
            new("vs", "Open the solution in Visual Studio; VS Code can't debug it", false, "VS Code debugs it with the C# extension, which extensions.json recommends."),
            new("run", "Run dotnet run in its folder and attach to it", false, "That works, but launch.json already starts it under the debugger.")
        ]));

    public static readonly GuideStop Ai = new("ai", "AI tools", BitIconName.Robot, "AI tools: MCP servers and what agents may do",
        "Each AI coding tool gets the same MCP servers and the same permissions, in the file it reads.",
        [
            new GuideText("MCP, the [Model Context Protocol](https://modelcontextprotocol.io), connects an AI agent to tools outside it. The project gives every agent these servers:"),
            new GuideCode(ProjectFilesFacts.Mcp),
            new GuideTable(["Server", "What it gives the agent"],
            [
                ["`bitfabric-public`", "bit Fabric's public server, with no sign-in: the bit BlazorUI and Butil documentation tools, `AskGitHubRepository` for the third-party libraries the project builds on, `GetBitFabricReleases` for whether a bit platform version is the newest and the notes of every newer one, the source code of bitfoundation/bitplatform (`FindBitPlatformSymbols`, `GetBitPlatformSymbolSource`), and the Microsoft Docs tools. `EvaluateBitFabric` and `AskBitFabric` answer anyone about bit Fabric itself."],
                ["`dev-mcp-test`, `dev-mcp-production`", "your own api's `/dev-mcp` on Test and Production: its logs, traces, health, database and background jobs, read only, for the troubleshoot skill, behind a sign-in with two-factor authentication. Put your servers' addresses in place of the placeholders."],
                ["`bitfabric`", "your project on bit Fabric: its health checks, incidents, scans, deployments and status page"],
                ["`aspire`", "the Aspire CLI's server, for the running app's resources, logs and traces"],
                ["`playwright`", "a browser the agent drives, to check the running app"]
            ]),
            new GuideText("Every other bit library has an MCP server of its own, which `AGENTS.md` lists and the agent connects to when it needs it. You can add more, such as your company's documentation."),
            new GuideCallout(true, "One list, five files", "Each tool reads its own file: `.mcp.json` (Claude Code, GitHub Copilot and Visual Studio), `.cursor/mcp.json` (Cursor), `.gemini/settings.json` (Gemini CLI and Gemini Code Assist), `.junie/mcp/mcp.json` (JetBrains Junie) and `.codex/config.toml` (OpenAI Codex, once you trust the folder). Add or change a server in all of them."),
            new GuideText("The same files let the agents work without stopping to ask: run the project's everyday commands (`dotnet`, `bit`, `aspire`, `git`, `gh`, `npm` and the container engine's), edit files, read the docs' sites and call the tools that only read. What affects other people or can't be undone still asks: a `bitfabric` tool that changes a project for its whole team (acknowledging an incident, posting an incident update, running or scheduling scans, scheduling maintenance), a force push, `git reset --hard`, `git clean`, deleting the repository, and removing Podman's machine, its data or a volume. Each tool says whether it only reads with the MCP spec's annotations, and the settings follow them."),
            new GuideTable(["Tool", "Its settings"],
            [
                ["Claude Code", "`.claude/settings.json`: edits accepted, the task worktrees' folder next to the project reachable, the read-only MCP tools allowed by name"],
                ["OpenAI Codex", "`.codex/config.toml` (the sandbox writes the project and reaches the network; the MCP servers ask only before a tool not marked read-only) and `.codex/rules/default.rules`"],
                ["Gemini CLI", "`.gemini/settings.json`: edits accepted, the commands and `bitfabric`'s read-only tools allowed, the other servers trusted"],
                ["GitHub Copilot", "`.vscode/settings.json`: autopilot for new chats, assisted approvals in Copilot's own sessions (it asks only about a risky call), up to 1000 requests before it asks to go on, the commands and the docs' sites approved, instructions naming the tools that change something"]
            ]),
            new GuideText("A tool reads its settings only in a folder it trusts: `bit new` and `bit setup` trust the project's folder for each of them, and `bit trust` does it for a clone. Nothing goes into a tool's settings for every folder on your computer. The Agent skills board, `/boards/agent-skills`, covers `AGENTS.md`, the instructions every agent reads, and the skills.")
        ],
        new("mirror", "You add a server to .mcp.json. Claude Code and Copilot use it, Gemini CLI doesn't see it. Why?",
        [
            new("mirror", "Gemini CLI reads .gemini/settings.json, which you didn't change", true, "Each tool reads its own file; the same list is kept in all five."),
            new("restart", "Gemini CLI only needs a restart", false, "It never reads .mcp.json at all."),
            new("trust", "Gemini CLI doesn't trust the folder", false, "Then it wouldn't use the project's other servers either.")
        ]));

    public static readonly GuideStop Translate = new("translate", "Translations", BitIconName.Translate, "Bit.ResxTranslator.json: bit translate's settings",
        "bit translate fills in each language's missing .resx translations with an AI model; this file says which languages, files and model.",
        [
            new GuideText("You write each text in English, in a `.resx` file such as `AppStrings.resx`. `bit translate` then writes the texts each language's file is missing, `AppStrings.nl.resx` (Dutch), `AppStrings.fa.resx` (Persian) and the rest, and keeps the translations already there. The Localization board (`/boards/localization`) has the whole flow."),
            new GuideCode(ProjectFilesFacts.Translator),
            new GuideList(
                "`SupportedLanguages`: the 10 languages besides English: Dutch, Persian, Swedish, Hindi, Chinese, Spanish, French, Arabic, German and Danish.",
                "`ResxPaths`: the `.resx` files of the shared code, the server, the client and the Workbench.",
                "`OpenAI`: any OpenAI-compatible model: OpenAI's, or Google AI Studio, xAI or Azure AI Foundry, whose endpoints the file lists. Put the key in the `OpenAI__ApiKey` environment variable rather than in the file, which is committed."),
            new GuideText("Run it anywhere in the project; `dnx` fetches the bit CLI, nothing is installed:"),
            new GuideCode(new(ProjectFilesFacts.TranslatorFile, ProjectFilesFacts.TranslateCommand, [])),
            new GuideText("Or `bit translate` with the bit CLI installed. `--check` calls no model and fails when a translation is missing, for CI; `-l fa` translates one language only."),
            new GuideCallout(false, "A new language, in order", $"Add its code to `SupportedLanguages` (`\"it\"` for Italian); add its culture to `CultureInfoManager.SupportedCultures` (`{ProjectFilesFacts.CultureInfoManagerFile}`); add its prefixes to `DataPathPrefixes` in the Android app's `MainActivity.cs`, so its links open in the app; then run `bit translate`.")
        ],
        new("italian", "You add \"it\" to SupportedLanguages and run bit translate. The .it.resx files are there, but the app offers no Italian. Why?",
        [
            new("culture", "CultureInfoManager.SupportedCultures doesn't list it yet", true, "The app's languages come from SupportedCultures; the translator's settings only say which files to write."),
            new("restart", "The app needs bit translate run again", false, "The files are written; the app just doesn't know the culture."),
            new("resx", "The .resx files need to be added to the .csproj", false, "The SDK picks up every .resx in the project by itself.")
        ]));

    public static readonly GuideStop Records = new("records", "Project records", BitIconName.Info, "README, bit.json and specs: what the project knows about itself",
        "The welcome page, how the project was made, and what the product does and why.",
        [
            //#if (multitenant == true)
            new GuideText("`README.md` is what GitHub shows on the repository's page: how to set the project up on another computer through bitfabric.co/setup, the accounts the database seeds (a global admin, and the `store` tenant's admin and member) with their password, which is random for every project, and how to monitor the project on bit Fabric."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("`README.md` is what GitHub shows on the repository's page: how to set the project up on another computer through bitfabric.co/setup, the global admin account the database seeds with its password, which is random for every project, and how to monitor the project on bit Fabric."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideText("`bit.json` records how the project was made: the template (`bit-bp`), its version, the project's name and the value of every template option."),
            new GuideCode(ProjectFilesFacts.BitJson),
            new GuideList(
                "`bit diff` and the template-diff skill read the version and the options to make the project again on both sides of a change: an older and a newer template, another .NET version, or a feature switched off and on. The skill updates what it changes here.",
                "`Server.Shared`'s build reads the version too, and the app serves it as `bit_template_version` in its OAuth protected resource metadata, which an MCP client reads before it signs in, so a monitor can tell which template version an app is on.",
                "In the project's folder, `bit` runs each command with the newest bit CLI that works with that version, so the whole team runs the same one: an older bit updates itself, and one too new for the project runs an older one until the project is upgraded.",
                "A bit CLI that turns out not to work with the project: add `\"cli\": { \"maxVersion\": \"...\" }` with the newest that does. `bit update --lock <version>` holds the project on one bit CLI (`\"cli\": { \"version\": \"...\" }`), `bit update --unlock` lets it move again, and `BIT_CLI_VERSION=<version>` runs one command with another."),
            new GuideCallout(true, "Keep bit.json, and keep it true", "The bit CLI may keep more of what it needs there. When you change the project in a way that matches an option, such as removing .NET Aspire by hand, change that option's value, so the next upgrade compares the right templates."),
            new GuideText("`specs/` holds what the product does and why, next to the code: a spec per feature area with its requirements, acceptance criteria, decisions and open questions, and a plan per larger change (`specs/README.md`). A new project starts with the specs of the features it was made with, such as sign-in, sessions and user groups. The whole team reads it, product people included, and so does every AI tool: `AGENTS.md` has agents read a feature's spec before changing it and write the decisions a conversation settles into it, and the ai-dlc skill keeps its plans there, so work can be resumed in another session or tool and reviewed with the code.")
        ],
        new("aspire", "You removed .NET Aspire from the project by hand. What do you change in bit.json?",
        [
            new("option", "Set the aspire option to false", true, "The next upgrade makes the project again from bit.json's options; a stale one would compare against a template with Aspire."),
            new("nothing", "Nothing: bit.json only records the past", false, "bit diff and the template-diff skill read it for every upgrade."),
            new("delete", "Delete bit.json, it's out of date now", false, "The bit CLI needs it to pick its version and to upgrade the project.")
        ]));

    public static readonly GuideStop Workflows = new("workflows", "Workflows", BitIconName.BuildQueue, ".github/workflows: CI and the deployments",
        "Four GitHub Actions workflows build, test and deploy the project; a tag starts each deployment.",
        [
            new GuideTable(["Workflow", "What starts it", "What it does"],
            [
                ["`ci.yml`", "each CD runs it first; by hand only when truly needed", "builds, checks the formatting and the api, runs the tests"],
                ["`cd-test.yml`", "the tag `test-<short commit id>`, on a commit to try before it reaches `main`; by hand on such a tag to go back to it", "deploys to Test"],
                ["`cd-production.yml`", "the tag `v<Version>`, the `Version` of `src/Directory.Build.props`, on a commit of `main`; by hand on such a tag to roll back", "deploys to Production"],
                ["`cd-template.yml`", "the two CD workflows above, with the environment's name", "the deployment itself, the same for every environment"]
            ]),
            //#if (aspire == true)
            new GuideText("A deployment has two phases. The images are built on a GitHub-hosted runner, which has the SDKs; a self-hosted runner on your server, labeled with the environment's name, then pulls and runs them. The server needs no SDK and no source code."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("This project has no .NET Aspire app host, so the workflows don't deploy the server; they do once .NET Aspire is in the project, which the template-diff skill brings in."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideText("To try a commit on Test: `git tag test-<short commit id>` on it, then `git push origin test-<short commit id>`. A Production tag is pushed the same way, on `main`."),
            new GuideText("The jobs that build the Windows, Android and iOS apps are off until the app ships on that platform, since each run spends Actions minutes. The CI/CD board (`/boards/ci-cd`) has the rest: the environments, each job and the secrets each one needs.")
        ],
        new("tag", "You want to try your branch on Test before merging it. What starts the deployment?",
        [
            new("tag", "Pushing the tag test-<short commit id> on its last commit", true, "cd-test.yml runs on test- tags, and checks the tag names its own commit."),
            new("push", "Pushing the branch", false, "No workflow runs on a push; a deployment starts only from a tag, or by hand."),
            new("template", "Running cd-template.yml by hand", false, "It's called by the two CD workflows with an environment; it has no trigger of its own.")
        ]));

    public static readonly GuideStop DevContainer = new("devcontainer", "Dev container", BitIconName.Cloud, "Dev containers and GitHub Codespaces",
        "The same development machine for everyone, in a container on your computer or in GitHub Codespaces.",
        [
            new GuideText("`.devcontainer/devcontainer.json` describes a development environment in a container: the .NET SDK image, Docker inside it, and once it's created, `bit setup`, which does the rest the way it does on any machine: Node.js, the Aspire CLI, the build tools, the development certificate, the packages, the build, and Chromium for the UI tests. The `bit` command stays in its terminal, for `bit doctor` and `bit translate`."),
            new GuideCode(ProjectFilesFacts.DevContainer),
            new GuideList(
                "Nothing to install on your computer but Docker: no .NET SDK, no Node.js.",
                "The same on Windows, macOS and Linux, and kept apart from the rest of your machine.",
                "One click on GitHub Codespaces, whose prebuilds run the setup ahead of time."),
            new GuideText("To use it: install Docker (or Podman, with VS Code's `dev.containers.dockerPath` set to `podman`) and VS Code's Dev Containers extension, open the project, pick Reopen in Container, and wait for the container to build and `bit setup` to finish."),
            new GuideText("From your own terminal, `bit codespace` runs the project in your branch's codespace, which it reuses, starts when it's stopped and creates only when there's none, and forwards the app's ports, the ones `forwardPorts` lists, so the app opens at the same `localhost` address as when it runs locally. `bit codespace code` opens the codespace in VS Code; `bit codespace stop` and `bit codespace delete` stop or delete it. The `sshd` feature is what lets bit run the project there."),
            //#if (aspire == true)
            new GuideText("`aspire.config.json` tells the Aspire CLI where the app host is and which of its features are on, so `aspire start` and `aspire run` work from the project's root.")
            //#endif
        ],
        new("codespace", "You run bit codespace twice on the same branch. How many codespaces do you have?",
        [
            new("one", "One: it reuses the branch's codespace", true, "It starts the branch's codespace when it's stopped, and creates one only when there's none."),
            new("two", "Two: each run creates one", false, "bit reuses it, so you pay for one."),
            new("none", "None until you run bit codespace code", false, "bit codespace creates it when there's none; code only opens it in VS Code.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Style, Sdk, Solutions, Build, Packages, Clean, Git, Ides, Ai, Translate, Records, Workflows, DevContainer];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Code, ".editorconfig sets the style; CI and bit check fail on whitespace that doesn't match, and bit check --fix formats it."),
        new(BitIconName.Settings, "global.json pins the .NET SDK, rolling forward within the same version, and the test runner."),
        new(BitIconName.Stack, "Boilerplate.slnx has every project; Boilerplate.Web.slnf leaves the native apps out, for a faster load and build."),
        new(BitIconName.Build, "src/Directory.Build.props: the app's Version, the environment and platform constants, global usings, for every project."),
        new(BitIconName.Package, "Every package version is in src/Directory.Packages.props; a PackageReference never has one."),
        new(BitIconName.Delete, "bit clean (Clean.bat, Clean.sh) deletes only what git ignores; bit setup builds again."),
        new(BitIconName.BranchFork, "Generated files, build outputs and secrets stay out of git; line endings stay LF."),
        new(BitIconName.Devices3, ".vsconfig, settings.VisualStudio.json and .vscode set up each IDE when the project opens."),
        new(BitIconName.Robot, "Six files give every AI tool the same MCP servers and permissions; change them together."),
        new(BitIconName.Translate, "Bit.ResxTranslator.json says which languages bit translate writes; a new language also goes into SupportedCultures."),
        new(BitIconName.Info, "bit.json records the template version and options; keep it true for the next upgrade."),
        new(BitIconName.BuildQueue, "A test- tag deploys to Test, a v tag on main to Production; each runs CI first."),
        new(BitIconName.Cloud, "The dev container and bit codespace give everyone the same machine, set up by bit setup.")
    ];
}
