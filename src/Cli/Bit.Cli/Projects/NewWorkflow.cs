using System.Diagnostics;
using Bit.Cli.Commands;
using Bit.Cli.Infrastructure;
using Bit.Cli.Telemetry;
using Bit.Cli.Templates;
using Bit.Cli.Tools;
using Spectre.Console;

namespace Bit.Cli.Projects;

public sealed partial class NewWorkflow(CliServices cli)
{
    private const string CreateProjectPage = "https://bitfabric.co/new";

    private static readonly string[] notInSetup = ["certificate", "git", "trial-license", "format", "github-login", "github-repo"];

    public async Task<int> RunAsync(NewRequest request, CancellationToken cancellationToken)
    {
        if (request.Yes || request.NonInteractive)
        {
            cli.DisablePrompts(systemToo: request.NonInteractive);
        }

        // What no other bit would see differently comes before it's looked for
        if (request.Name is null)
            return cli.UsageError("name-missing", $"Pass the project name: bit new <name>. {CreateProjectPage} builds the whole command.");

        if (request.GitHubRepo && request.NoGit)
            return cli.UsageError("github-repo-no-git", "--github-repo pushes the project's git repository, so it can't go with --no-git.");

        var interactive = cli.IsInteractive && cli.Prompter.CanPrompt;
        var newer = await cli.SelfUpdate.FindTargetAsync(request, cancellationToken);

        if (newer is not null && request.DryRun is false && await cli.SelfUpdate.HandOffAsync(newer, request, cancellationToken) is { } handedOffExitCode)
            return handedOffExitCode;

        WriteHeader(cli);

        var package = request.TemplatePackage is null ? null : Path.GetFullPath(request.TemplatePackage, cli.Environment.CurrentDirectory);

        if (package is not null && Path.Exists(package) is false)
            return cli.UsageError("template-package-missing", $"There's no template package or folder at {package}.");

        if (request.TemplateVersion is { } version && TemplateSource.IsVersion(version) is false)
            return cli.UsageError("not-a-version", $"'{version}' isn't a bit Boilerplate version, such as {BuildInfo.Version}.");

        var manifest = (package is null ? null : TemplateSource.ReadManifest(package)) ?? TemplateManifest.Embedded;
        var selection = new TemplateSelection(manifest);

        foreach (var (option, value) in request.TemplateValues)
        {
            if (selection.Set(option, value) is { } error)
                return cli.UsageError("template-option-invalid", error);
        }

        if (UnknownOption(request, manifest) is { } unknownOption)
            return cli.UsageError("option-unknown", unknownOption);

        var name = request.Name;

        var typeNames = package is null ? TypeNames.Template : TypeNames.FromPackage(package);
        var namespaceNames = package is null ? NamespaceNames.Template : NamespaceNames.FromPackage(package);

        if (ExtraWords(request.ExtraTemplateArguments) is { Count: > 0 } words)
            return cli.UsageError("name-invalid", $"bit new takes one name, without spaces, and doesn't know what to do with '{string.Join(' ', words)}'. Try: bit new {ProjectName.Suggest($"{name} {string.Join(' ', words)}", typeNames, namespaceNames)}");

        if (ProjectName.Validate(name, typeNames, namespaceNames) is { } nameError)
            return cli.UsageError("name-invalid", $"{nameError} Try: bit new {ProjectName.Suggest(name, typeNames, namespaceNames)}");

        Guid? projectId = null;

        if (request.ProjectId is { } givenId)
        {
            if (Guid.TryParse(givenId.Trim(), out var parsedId) is false || parsedId == Guid.Empty)
                return cli.UsageError("project-id-invalid", "--project-id takes a project's id: a GUID such as 3f2504e0-4f89-41d3-9a0c-0305e82c3301, and not all zeros.");

            projectId = parsedId;
        }

        if (request.Output?.StartsWith('-') is true)
            return cli.UsageError("output-missing", $"--output needs a folder, not '{request.Output}'.");

        var (directory, relocated) = ProjectLocation.Choose(cli.Environment, Path.GetFullPath(request.Output ?? name, cli.Environment.CurrentDirectory), name);

        if (relocated is not null && request.Output is not null)
            return cli.UsageError("output-unusable", $"{relocated}. Pick another folder with -o, or leave -o out.");

        if (relocated is not null)
        {
            cli.Console.Warn($"{relocated}, so bit creates {name} in {directory}.");
            cli.Log.Write($"Project folder: {relocated}, using {directory}");
        }

        if (ProjectLocation.IsInOneDrive(cli.Environment, directory))
        {
            cli.Console.Warn($"{directory} is in OneDrive, which uploads every file a build writes. The project builds faster in a folder outside it.");
        }

        if (File.Exists(directory))
            return cli.UsageError("folder-not-empty", $"{directory} is a file. Pick another name, or a folder with -o.");

        // A project whose creation broke off has no id yet, and bit setup couldn't complete it
        if (ProjectLocation.IsFree(directory) is false)
            return cli.UsageError("folder-not-empty", ProjectContext.FindProjectName(directory) is { } existing && Licensing.BitJsonFile.Read(Path.Combine(directory, ProjectBit.FileName))?.ProjectId is not null
                ? $"{directory} already has the project {existing}. bit setup in that folder gets it ready; for a new one, pick another name, or a folder with -o."
                : $"{directory} already exists and isn't empty. Pick another name, or a folder with -o.");

        var (platforms, platformError) = SharedOptions.ParsePlatforms(request.Platforms, cli.Environment.Os);

        if (platformError is not null)
            return cli.UsageError("platforms-invalid", platformError);

        if (Platforms.HasNativeApp(platforms) && ProjectName.ValidateAppId(name) is { } appIdError)
            return cli.UsageError("app-id-invalid", appIdError);

        if (request.PropertyError is not null)
            return cli.UsageError("properties-invalid", request.PropertyError);

        if (ToolCatalog.UnknownIn(request.Tools) is { } unknownTool)
            return cli.UsageError("tool-unknown", unknownTool);

        var ide = request.NoOpen ? IdeLocator.None : request.Ide;
        var requirements = (package is null ? TemplateRequirements.Embedded : TemplateRequirements.FromPackage(package)).For(selection);
        var needs = new ToolNeeds { Aspire = selection.Aspire, Containers = selection.AspireContainers(), ContainersRequired = selection.NeedsContainers, NativeWebAssembly = true, GitHubRepo = request.GitHubRepo, Platforms = platforms, Ide = ide, Sdk = requirements.Sdk, NodeMajor = requirements.NodeMajor, AspireVersion = requirements.Aspire };
        var hardware = request.NoSetup ? null : ProbeHardwareAsync(cli, directory, cancellationToken);
        var selectedTools = request.NoTools ? [] : await ChooseToolsAsync(cli, needs, request.Tools, request.ToolsGiven, interactive, hardware, cancellationToken);

        if (request.NoTools && hardware is not null)
        {
            WriteHardwareWarnings(cli, await hardware, needs);
        }

        ide ??= DefaultIde(cli, selectedTools);

        var context = new ProjectContext { Name = name, Directory = directory, Platforms = platforms, Template = selection, BuildProperties = request.Properties };
        var administrator = await AdministratorNeeds.FindAsync(cli, selectedTools, needs, workloads: request.NoSetup is false && request.NoWorkloads is false, browser: request.NoBuild is false && request.NoBrowsers is false, cancellationToken);
        var runMode = ProjectRun.Mode(cli, selection.Aspire, request.NoBuild, request.NoRun);

        TagTelemetry(selection, platforms, selectedTools, ide, request);
        WritePlan(context, selection, selectedTools, ide, request, projectId, administrator, runMode);

        if (request.DryRun)
        {
            if (newer is not null)
            {
                cli.Console.Dim($"Without --dry-run, bit {newer} would create it.");
            }

            cli.Console.Out.MarkupLine("[grey]Dry run: nothing was changed.[/]");
            return CliApp.ExitOk;
        }

        if (interactive && cli.Prompter.Confirm("Create it?", true) is false)
        {
            cli.Console.Dim("Nothing was created.");
            return CliApp.ExitOk;
        }

        cli.Console.Out.WriteLine();
        ShowAgentIdeas(cli);

        var stopwatch = Stopwatch.StartNew();
        var steps = new StepRunner(cli);
        var projectSteps = new ProjectSteps(cli, context);

        await AdministratorNeeds.StartAsync(cli, administrator, cancellationToken);

        try
        {
            if (selectedTools.Count > 0)
            {
                await new ToolInstaller(cli, steps).InstallAsync(selectedTools, CreateToolContext(cli, needs), cancellationToken);
            }

            // While somebody is at the terminal, and before the first commit, which can then carry the account's name
            if (request.GitHubRepo && await projectSteps.CanSignInToGitHubAsync(cancellationToken))
            {
                await steps.RunAsync("github-login", "Signing in to GitHub in your browser", projectSteps.GitHubSignInAsync, cancellationToken, needsTerminal: true);
            }

            if (await CreateAsync(steps, context, selection, request, projectId, cancellationToken) is false)
            {
                WriteTryAgain($"{name} wasn't created", directory, request);
                WriteLog(cli, steps.AnyFailed);
                return CliApp.ExitFailed;
            }

            if (request.NoCertificate is false)
            {
                await RunProjectStepAsync(steps, context, "certificate", "Creating a unique app certificate and web push keys", projectSteps.AppCertificateAsync, cancellationToken);
            }

            if (request.NoGit is false)
            {
                await RunProjectStepAsync(steps, context, "git", "Initializing git", projectSteps.GitAsync, cancellationToken);
                await RunProjectStepAsync(steps, context, "trial-license", "Getting a trial license", projectSteps.TrialLicenseAsync, cancellationToken);
            }

            var ready = await RunSetupStepsAsync(cli, steps, context, projectSteps, request.NoWorkloads, request.NoRestore, request.NoBuild, request.NoBrowsers, cancellationToken);

            if (context.BuildsSolution is false)
            {
                await AdministratorNeeds.EndAsync(cli);
            }

            if (ready is false)
            {
                steps.Add("migration", StepResult.Skipped("Skipped the migration and the first start", "they need the step that failed"));
            }

            if (ready && request.NoMigration is false && request.NoRestore && selection.Database is not "Other")
            {
                steps.Add("migration", StepResult.Skipped("Skipped the initial migration", "bit setup adds it"));
            }
            else if (ready && request.NoMigration is false)
            {
                await RunProjectStepAsync(steps, context, "migration", "Adding the Initial EF Core migration", (progress, ct) => projectSteps.MigrationAsync(format: request.NoFormat, progress, ct), cancellationToken);
            }

            if (request.NoFormat is false)
            {
                await RunProjectStepAsync(steps, context, "format", "Formatting the code", (progress, ct) => projectSteps.FormatAsync(restored: ready && request.NoRestore is false, progress, ct), cancellationToken);
            }

            if (request.GitHubRepo)
            {
                await RunProjectStepAsync(steps, context, "github-repo", "Creating a private GitHub repo", projectSteps.GitHubRepositoryAsync, cancellationToken);
            }

            // After bit's own commits and first push, which carry only the template
            if (request.NoGit is false)
            {
                await RunProjectStepAsync(steps, context, "git-hooks", "Setting up the git hooks", projectSteps.GitHooksAsync, cancellationToken);
            }

            if (ide is IdeLocator.VsCode)
            {
                await RunProjectStepAsync(steps, context, "vscode-extensions", "Installing VS Code extensions", projectSteps.VsCodeExtensionsAsync, cancellationToken);
            }

            // After the extensions, so Claude Code and Codex just installed in VS Code are trusted too
            if (request.NoTrust is false)
            {
                await RunProjectStepAsync(steps, context, "trust", "Trusting the folder", projectSteps.TrustAsync, cancellationToken);
            }

            // Before the first start, which can take long or get stuck, so the AI agent in the IDE is there to help, and after
            // the format commit, which would take in an edit made in the IDE, and the GitHub sign-in, whose code in the
            // terminal the IDE would cover
            if (ide is not IdeLocator.None)
            {
                await RunProjectStepAsync(steps, context, "open", "Opening the IDE", (progress, ct) => projectSteps.OpenIdeAsync(ide, progress, ct, isTrusted: request.NoTrust is false), cancellationToken);
            }

            if (ready && runMode is not ProjectRunMode.None)
            {
                await ProjectRun.RunProjectAsync(cli, steps, context, projectSteps, runMode, selection.Aspire, cancellationToken);
            }

            if (ready)
            {
                await RunNativeStepsAsync(cli, steps, context, projectSteps, request.NoWorkloads, request.NoRestore, request.NoBuild, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // bit setup finishes the steps from the SDK check on, but not the certificate and git, which come before it
            if (steps.Reports.Any(r => r.Id is "sdk"))
            {
                cli.Console.Out.MarkupLine($"  [yellow bold]{Markup.Escape(name)} isn't finished[/]");
                cli.Console.Out.MarkupLine("  [bold]To finish[/]");
                cli.Console.Commands(SetupCommands(cli, directory));
            }
            else
            {
                WriteTryAgain($"{name} isn't finished", directory, request);
            }

            throw;
        }
        finally
        {
            await AdministratorNeeds.EndAsync(cli);
        }

        WriteSummary(cli, steps, context, stopwatch.Elapsed, request.NoSetup);

        return steps.AnyFailed ? CliApp.ExitFailed : CliApp.ExitOk;
    }

    /// <summary>
    /// The first option bit new would hand dotnet new that the template doesn't have either, which dotnet new would refuse
    /// only once the tools are installed. Written after a yes/no option, it is mostly an attempt to turn that one off.
    /// </summary>
    private static string? UnknownOption(NewRequest request, TemplateManifest manifest)
    {
        foreach (var token in request.ExtraTemplateArguments.Where(t => t.StartsWith('-')))
        {
            var name = token.TrimStart('-').Split('=', ':')[0];

            if (manifest.Find(name) is { } known && known.Name != name)
                return $"bit new has no {token} option. Write it --{known.Name}.";

            if (manifest.Takes(name))
                continue;

            var index = request.Arguments.ToList().IndexOf(token);
            var before = index > 0 ? request.Arguments[index - 1] : "";
            var afterYesNo = before.StartsWith('-') && (request.YesNoOptions.Contains(before) || manifest.Find(before.TrimStart('-'))?.Type is TemplateParameterType.Bool);

            return afterYesNo ? $"bit new has no {token} option. To turn {before} off, write {before} no." : $"bit new has no {token} option. bit new --help lists them.";
        }

        return null;
    }

    /// <summary>The words that belong to no option: neither one itself nor the value after one bit hands to dotnet new, such as --helpUrl's.</summary>
    private static List<string> ExtraWords(IReadOnlyList<string> arguments) =>
        [.. arguments.Where((word, i) => word.StartsWith('-') is false && (i == 0 || arguments[i - 1].StartsWith('-') is false))];

    public static void ShowAgentIdeas(CliServices cli)
    {
        if (cli.HasTerminal && cli.Environment.CodingAgent is null)
        {
            cli.Console.Ideas = new AgentIdeas();
        }
    }

    public static async Task<bool> RunSetupStepsAsync(CliServices cli, StepRunner steps, ProjectContext context, ProjectSteps projectSteps, bool noWorkloads, bool noRestore, bool noBuild, bool noBrowsers, CancellationToken cancellationToken)
    {
        await RunProjectStepAsync(steps, context, "sdk", "Checking the .NET SDK", projectSteps.SdkAsync, cancellationToken);

        if (steps.Reports.LastOrDefault() is { Id: "sdk", Result.Status: StepStatus.Failed })
        {
            steps.Add("setup", StepResult.Skipped($"Skipped {Platforms.BuildSupport(context.Platforms)}, restore and build", "they need the project's .NET SDK"));
            return false;
        }

        if (cli.Environment.IsCI is false && Directory.Exists(context.AppHostDirectory))
        {
            await RunProjectStepAsync(steps, context, "container-runtime", "Checking the container runtime", projectSteps.ContainerRuntimeAsync, cancellationToken);
        }

        if (noWorkloads is false)
        {
            await RunProjectStepAsync(steps, context, "workloads", $"Installing {Platforms.BuildSupport([Platform.Web])}", projectSteps.WorkloadsAsync, cancellationToken);
        }

        if (noRestore is false)
        {
            await RunProjectStepAsync(steps, context, "restore", "Restoring NuGet packages", projectSteps.RestoreAsync, cancellationToken);

            if (steps.Reports.LastOrDefault() is { Id: "restore", Result.Status: StepStatus.Failed })
            {
                steps.Add("build", StepResult.Skipped("Skipped the build", "it needs the NuGet packages"));
                return false;
            }
        }

        if (noBuild is false)
        {
            await RunProjectStepAsync(steps, context, "build", "Building the web app", projectSteps.BuildAsync, cancellationToken);
        }

        if (noBuild is false && noBrowsers is false)
        {
            await RunProjectStepAsync(steps, context, "playwright", "Installing Chromium for UI tests", projectSteps.PlaywrightAsync, cancellationToken);
        }

        return true;
    }

    public static async Task RunNativeStepsAsync(CliServices cli, StepRunner steps, ProjectContext context, ProjectSteps projectSteps, bool noWorkloads, bool noRestore, bool noBuild, CancellationToken cancellationToken)
    {
        if (context.BuildsSolution is false)
        {
            if (context.Platforms.Contains(Platform.Linux))
            {
                await RunLinuxStepsAsync(steps, context, projectSteps, noRestore, noBuild, cancellationToken);
            }

            return;
        }

        if (noWorkloads is false)
        {
            await RunProjectStepAsync(steps, context, "native-workloads", $"Installing {Platforms.NativeBuildSupport(context.Platforms)}", projectSteps.NativeWorkloadsAsync, cancellationToken);
            await RunProjectStepAsync(steps, context, "android", "Installing the Android SDK and Java", projectSteps.AndroidDependenciesAsync, cancellationToken);
        }

        if (cli.Environment.IsMacOS)
        {
            await RunProjectStepAsync(steps, context, "xcode", "Checking Xcode", projectSteps.XcodeAsync, cancellationToken);
        }

        if (noRestore is false)
        {
            await RunProjectStepAsync(steps, context, "native-restore", "Restoring the native apps' NuGet packages", projectSteps.NativeRestoreAsync, cancellationToken);
        }

        if (noBuild)
            return;

        var projects = context.ProjectsOutsideWebFilter;

        if (projects.Count == 0)
        {
            steps.Add("native-build", context.Exists
                ? StepResult.Skipped("Didn't build the native apps", $"{Path.GetFileName(context.Solution)} has no project that {Path.GetFileName(context.WebSolutionFilter)} leaves out")
                : StepResult.Skipped("Building the native apps", "the project wasn't created"));
        }

        foreach (var project in projects)
        {
            await RunProjectStepAsync(steps, context, "native-build", $"Building {Path.GetFileNameWithoutExtension(project)}", (progress, ct) => projectSteps.BuildProjectAsync(project, progress, ct), cancellationToken);
        }
    }

    private static async Task RunLinuxStepsAsync(StepRunner steps, ProjectContext context, ProjectSteps projectSteps, bool noRestore, bool noBuild, CancellationToken cancellationToken)
    {
        var linux = context.LinuxProject;

        if (context.Exists && File.Exists(Path.Combine(context.Directory, linux)) is false)
        {
            steps.Add("linux-build", StepResult.Skipped("Didn't build the Linux app", $"{context.Name} has no {linux}; --linux names its .csproj"));
            return;
        }

        if (noRestore is false)
        {
            await RunProjectStepAsync(steps, context, "linux-restore", "Restoring the Linux app's NuGet packages", (progress, ct) => projectSteps.RestoreProjectAsync(linux, progress, ct), cancellationToken);
        }

        if (noBuild is false)
        {
            await RunProjectStepAsync(steps, context, "linux-build", $"Building {Path.GetFileNameWithoutExtension(linux)}", (progress, ct) => projectSteps.BuildProjectAsync(linux, progress, ct), cancellationToken);
        }
    }

    public static async Task RunProjectStepAsync(StepRunner steps, ProjectContext context, string id, string title, Func<Action<string>, CancellationToken, Task<StepResult>> work, CancellationToken cancellationToken)
    {
        if (context.Exists is false)
        {
            steps.Add(id, StepResult.Skipped(title, "the project wasn't created"));
            return;
        }

        await steps.RunAsync(id, title, work, cancellationToken);
    }

    public static ToolContext CreateToolContext(CliServices cli, ToolNeeds needs)
    {
        ToolInstaller.AddNewFolders(cli.Environment);
        return new ToolContext(cli.Environment, cli.Runner, needs, PackageManagers.Detect(cli.Environment, cli.Runner));
    }

    public static Task<HardwareFacts>? ProbeHardwareAsync(CliServices cli, string directory, CancellationToken cancellationToken)
    {
        if (cli.Environment.IsCI)
            return null;

        var existing = new DirectoryInfo(directory);

        while (existing is { Exists: false } && existing.Parent is not null)
        {
            existing = existing.Parent;
        }

        return Hardware.ProbeAsync(cli.Environment, cli.Runner, existing.FullName, cancellationToken);
    }

    public static void WriteHardwareWarnings(CliServices cli, HardwareFacts facts, ToolNeeds needs)
    {
        var warnings = Hardware.Evaluate(facts, needs, cli.Environment.Os);
        cli.Log.Write($"Hardware: {Hardware.Describe(facts)}");
        cli.Telemetry.SetTag(TelemetryFields.Hardware, string.Join(',', warnings.Select(w => w.Id)));

        foreach (var warning in warnings)
        {
            cli.Console.StepWarning(warning.Text, warning.Link is null ? null : $"How to turn it on: {warning.Link}");
        }
    }

    public static async Task<IReadOnlyList<ToolCheck>> ChooseToolsAsync(CliServices cli, ToolNeeds needs, IReadOnlyList<string> requested, bool requestedGiven, bool interactive, Task<HardwareFacts>? hardware, CancellationToken cancellationToken)
    {
        var context = CreateToolContext(cli, needs);
        var (checks, facts) = await cli.Console.RunWithStatusAsync("Checking this machine", async _ => (await ToolCatalog.CheckAsync(context, cancellationToken), hardware is null ? null : await hardware));

        if (facts is not null)
        {
            WriteHardwareWarnings(cli, facts, needs);
        }

        var missing = checks.Where(c => c.Status.IsSatisfied is false).ToList();

        cli.Log.Write("Tools: " + string.Join(", ", checks.Select(c => $"{c.Tool.Id}={c.Status.State}{(c.Status.Version is null ? "" : " " + c.Status.Version)}")));

        if (missing.Count == 0)
        {
            cli.Console.Step(StepStatus.Succeeded, "This machine has every tool the project needs");
            return [];
        }

        if (requestedGiven)
        {
            if (requested.Any(r => r.Equals("none", StringComparison.OrdinalIgnoreCase)))
                return [];

            return [.. missing.Where(c => requested.Contains(c.Tool.Id, StringComparer.OrdinalIgnoreCase))];
        }

        if (interactive is false)
            return [.. missing.Where(c => c.Needed)];

        cli.Console.Out.WriteLine();
        return ChooseMissing(cli, missing);
    }

    public static IReadOnlyList<ToolCheck> ChooseMissing(CliServices cli, IReadOnlyList<ToolCheck> missing)
    {
        cli.Console.Out.MarkupLine("[bold]Missing on this machine[/] [grey](the checked ones are recommended for this project; installing a tool accepts its license terms)[/]");

        return cli.Prompter.MultiSelect("Install these?", missing, missing.Where(c => c.Needed), DescribeTool, c => c.Tool.Name);
    }

    public static string DescribeTool(ToolCheck check)
    {
        var state = check.Status.State switch
        {
            ToolState.Outdated => $" (found {check.Status.Version}, {check.Status.Detail})",
            ToolState.NotRunning => $" ({check.Status.Detail ?? "installed, not running"})",
            ToolState.NeedsRepair => $" ({check.Status.Detail})",
            _ => ""
        };

        var how = check.Action switch
        {
            null when check.AfterHomebrew => ", after Homebrew",
            null => ", you install it",
            { Elevation: Elevation.Admin } => ", needs admin",
            { Elevation: Elevation.Sudo } => ", needs sudo",
            _ => ""
        };

        return $"{check.Action?.Title ?? check.Tool.Name}{state}: {check.Why}{how}";
    }

    public static void WriteHeader(CliServices cli)
    {
        var provenance = BuildInfo.RunUrl is null
            ? $"local build{(BuildInfo.ShortCommit is null ? "" : $" of {BuildInfo.ShortCommit}")}"
            : $"built by GitHub Actions from {BuildInfo.ShortCommit}";

        cli.Console.Out.WriteLine();
        cli.Console.Out.MarkupLine($"  [bold blue]bit[/] [grey]CLI {Markup.Escape(BuildInfo.Version)}[/]");
        cli.Console.Out.MarkupLine($"  [grey]source-available under FCL-1.0-MIT at github.com/bitfoundation/bitfabric · {Markup.Escape(provenance)} · details: bit about[/]");
        cli.Console.Out.WriteLine();
    }

    public static HashSet<Platform> AskPlatforms(CliServices cli, HashSet<Platform> current)
    {
        var native = Platforms.AvailableOn(cli.Environment.Os).Where(p => p is not Platform.Web).ToList();

        if (native.Count == 0)
            return current;

        cli.Console.Out.MarkupLine($"[grey]Every project has the web, Android, iOS, Windows, macOS and Linux apps. Picking Android, iOS, macOS or Windows builds the whole solution on this machine, which needs several GB of extra build tools and minutes of build; Linux builds only its own app. Add them any time later from the project folder, e.g.[/] bit setup --platforms {Platforms.Name(native[0])}");

        var chosen = cli.Prompter.MultiSelect("Set up native apps on this machine now too?", native, native.Where(current.Contains), Platforms.Title);
        return [Platform.Web, .. chosen];
    }

    /// <summary>VS Code when it's installed, but none in CI or in a dev container or Codespace, which opens the folder itself.</summary>
    public static string DefaultIde(CliServices cli, IReadOnlyList<ToolCheck> tools)
    {
        if (cli.Environment.IsCI || cli.Environment.IsDevContainer)
            return IdeLocator.None;

        return IdeLocator.FindVsCode(cli.Environment, cli.Runner) is not null || tools.Any(t => t.Tool.Id is "vscode")
            ? IdeLocator.VsCode
            : IdeLocator.None;
    }

    /// <summary>Whether the project was created.</summary>
    private async Task<bool> CreateAsync(StepRunner steps, ProjectContext context, TemplateSelection selection, NewRequest request, Guid? projectId, CancellationToken cancellationToken)
    {
        var source = new TemplateSource(cli.Environment, cli.Runner, cli.Http);
        TemplatePackage? package = null;

        await steps.RunAsync("template", "Getting bit Boilerplate", async (progress, ct) =>
        {
            var (installed, result) = await source.EnsureInstalledAsync(request.TemplateVersion, request.TemplatePackage, progress, ct);
            package = installed;
            cli.Telemetry.SetTag(TelemetryFields.TemplateVersion, installed?.Version);

            return installed is null
                ? TemplateSource.Failed("Couldn't get bit Boilerplate", result)
                : StepResult.Succeeded(installed.Version is TemplateSource.FolderVersion ? "Got bit Boilerplate" : $"Got bit Boilerplate {installed.Version}", request.TemplatePackage is null ? installed.FromGitHubRelease ? "from its GitHub release" : "from nuget.org" : installed.Version is TemplateSource.FolderVersion ? "from its folder" : "from the local package");
        }, cancellationToken);

        if (package is null)
            return false;

        var created = await steps.RunAsync("create", $"Creating {context.Name}", async (progress, ct) =>
        {
            var manifest = TemplateSource.ReadManifest(package.PackagePath) ?? selection.Manifest;
            var arguments = selection.ToTemplateArguments().Concat(request.ExtraTemplateArguments).ToList();
            var result = await source.CreateAsync(package, manifest, context.Name, context.Directory, arguments, progress, ct);

            if (result.Succeeded is false)
                return TemplateSource.Failed($"Couldn't create {context.Name}", result);

            if (context.Exists is false)
                return StepResult.Failed($"Couldn't create {context.Name}", "dotnet new finished without creating the solution", hint: DiagnosticCodes.FirstErrorLine(result.Output)) with { Attempt = result.Spec?.Attempt };

            var readme = Path.Combine(context.Directory, "README.md");
            context.SeedPassword = File.Exists(readme) ? ReadSeedPassword(File.ReadAllText(readme)) : null;

            Licensing.NewProjectIdentity.Assign(context.Directory, projectId);

            var files = Directory.EnumerateFiles(context.Directory, "*", SearchOption.AllDirectories).Count();
            return StepResult.Succeeded($"Created {context.Name}", $"bit Boilerplate{(package.Version is TemplateSource.FolderVersion ? "" : $" {package.Version}")}, {files} files");
        }, cancellationToken);

        return created.Status is StepStatus.Succeeded;
    }

    private void TagTelemetry(TemplateSelection selection, IReadOnlySet<Platform> platforms, IReadOnlyList<ToolCheck> tools, string ide, NewRequest request)
    {
        foreach (var (name, value) in selection.Choices())
        {
            cli.Telemetry.SetTag(TelemetryFields.TemplatePrefix + name, value);
        }

        cli.Telemetry.SetTag(TelemetryFields.Platforms, string.Join(',', platforms.Order().Select(Platforms.Name)));
        cli.Telemetry.SetTag(TelemetryFields.Tools, string.Join(',', tools.Select(t => t.Tool.Id)));
        cli.Telemetry.SetTag(TelemetryFields.Ide, ide);
        cli.Telemetry.SetTag(TelemetryFields.TemplateVersion, request.TemplatePackage is null ? request.TemplateVersion ?? BuildInfo.Version : "local");
    }

    private void WritePlan(ProjectContext context, TemplateSelection selection, IReadOnlyList<ToolCheck> tools, string ide, NewRequest request, Guid? projectId, IReadOnlyList<AdministratorNeed> administrator, ProjectRunMode runMode)
    {
        var grid = new Grid().AddColumn(new GridColumn().NoWrap().PadRight(2)).AddColumn();

        void Row(string name, string value) => grid.AddRow($"[grey]{Markup.Escape(name)}[/]", Markup.Escape(value));

        var options = selection.NonDefaultValues().Select(v => v.Parameter.Type is TemplateParameterType.Bool
            ? (v.Value is "true" ? TemplateLabels.For(v.Parameter) : $"no {TemplateLabels.For(v.Parameter)}")
            : $"{TemplateLabels.For(v.Parameter)}: {v.Value}").ToList();

        Row("Project", $"{context.Name} in {context.Directory}");

        if (projectId is { } id)
        {
            Row("Id", $"{id:D}, from --project-id");
        }

        Row("Options", options.Count == 0 ? "the template's defaults" : string.Join(" · ", options));
        Row("Platforms", string.Join(", ", context.Platforms.Order().Select(Platforms.Title)));

        if (tools.Count > 0)
        {
            Row("Install", string.Join(", ", tools.Select(t => t.Tool.Name)));
        }

        string RestoreAndBuild(string what) => $"{(request.NoRestore ? "build" : request.NoBuild ? "restore" : "restore and build")} {what}";

        var stepsList = new List<string> { "create" };
        if (request.NoCertificate is false) stepsList.Add("unique app certificate and web push keys");
        if (request.NoGit is false) stepsList.Add("git with main");
        if (request.NoGit is false) stepsList.Add("trial license (bit Fabric gets the project's name and first commit)");
        stepsList.Add(".NET SDK check");
        if (selection.Aspire && cli.Environment.IsCI is false) stepsList.Add("container runtime for Aspire");
        if (request.NoWorkloads is false) stepsList.Add(Platforms.BuildSupport([Platform.Web]));
        if (request.NoRestore is false || request.NoBuild is false) stepsList.Add(RestoreAndBuild("the web app"));
        if (request.NoBuild is false && request.NoBrowsers is false) stepsList.Add("Chromium for UI tests");
        if (request.NoMigration is false && request.NoRestore is false && selection.Database is not "Other") stepsList.Add("initial migration");
        if (request.NoFormat is false) stepsList.Add("dotnet format");
        if (request.GitHubRepo) stepsList.Add("private GitHub repository");
        if (request.NoGit is false) stepsList.Add("git hooks");
        if (ide is IdeLocator.VsCode) stepsList.Add("VS Code extensions");
        if (request.NoTrust is false) stepsList.Add("trust for VS Code and AI tools");
        if (ide is not IdeLocator.None) stepsList.Add($"open in {IdeLocator.Title(ide)}");
        if (runMode is ProjectRunMode.Once) stepsList.Add("one Aspire start to get its containers ready");
        if (context.BuildsSolution && request.NoWorkloads is false) stepsList.Add($"{Platforms.NativeBuildSupport(context.Platforms)}, and the Android SDK, whose license terms bit accepts for you");
        if (context.BuildsSolution && cli.Environment.IsMacOS) stepsList.Add("Xcode check");
        if (context.BuildsSolution && (request.NoRestore is false || request.NoBuild is false)) stepsList.Add(RestoreAndBuild("the native apps"));
        else if (context.Platforms.Contains(Platform.Linux) && (request.NoRestore is false || request.NoBuild is false)) stepsList.Add(RestoreAndBuild("the Linux app"));
        Row("Then", string.Join(", ", stepsList));

        if (request.NoRestore is false && request.NoBuild is false)
        {
            Row("Takes", "ten minutes or more, and about 2 GB of downloads the first time");
        }

        cli.Console.Out.WriteLine();
        cli.Console.Out.Write(new Panel(grid).Header("[bold]bit new[/]").Border(BoxBorder.Rounded).BorderStyle(new Style(Color.Grey)).Padding(1, 0, 1, 0));

        AdministratorNeeds.WriteNote(cli, administrator);
        cli.Console.Out.WriteLine();
    }

    private void WriteTryAgain(string headline, string directory, NewRequest request)
    {
        cli.Console.Out.WriteLine();
        cli.Console.Out.MarkupLine($"  [red bold]{Markup.Escape(headline)}[/]");
        cli.Console.Out.WriteLine();
        cli.Console.Out.MarkupLine($"  [bold]To try again[/]{(ProjectLocation.IsFree(directory) ? "" : $" [grey]once you have deleted what is in {Markup.Escape(directory)}[/]")}");
        cli.Console.Commands("bit " + string.Join(' ', request.Arguments.Select(argument => ProcessSpec.ShellQuote(argument, cli.Environment.Os))));
    }

    private static string SetupCommands(CliServices cli, string directory) => ProcessSpec.CommandsIn(ProjectLocation.ForDisplay(cli.Environment.CurrentDirectory, directory), cli.Environment.Os, "bit setup");

    private static void WriteSummary(CliServices cli, StepRunner steps, ProjectContext context, TimeSpan elapsed, bool setupSkipped)
    {
        WriteHeadline(cli, steps, context.Name, elapsed);
        WriteToFinish(cli, steps, SetupCommands(cli, context.Directory));
        cli.Console.Out.WriteLine();

        var folder = Markup.Escape(ProcessSpec.ShellQuote(ProjectLocation.ForDisplay(cli.Environment.CurrentDirectory, context.Directory), cli.Environment.Os));

        if (setupSkipped)
        {
            cli.Console.Out.MarkupLine($"  [bold]Set it up[/]  cd {folder}  [grey]then[/]  bit setup");
        }

        cli.Console.Out.MarkupLine($"  [bold]Run it[/]     cd {folder}  [grey]then[/]  bit run");

        if (context.SeedPassword is { } password)
        {
            cli.Console.Out.MarkupLine($"  [bold]Sign in[/]    test@bitfabric.co, password {Markup.Escape(password)}  [grey]seeded accounts, remove them before you deploy[/]");
        }

        cli.Console.Out.MarkupLine("  [bold]Docs[/]       https://bitfabric.co");

        if (steps.Reports.Any(r => r.Result.Status is StepStatus.Failed or StepStatus.Warning))
        {
            WriteLog(cli, steps.AnyFailed);
        }

        cli.Console.Out.WriteLine();
    }

    public static void WriteHeadline(CliServices cli, StepRunner steps, string name, TimeSpan elapsed)
    {
        var failed = steps.Reports.Count(r => r.Result.Status is StepStatus.Failed);
        var warnings = steps.Reports.Count(r => r.Result.Status is StepStatus.Warning);
        var attention = failed > 0 ? $", {failed} step{(failed == 1 ? "" : "s")} failed" : warnings > 0 ? $", {warnings} step{(warnings == 1 ? " needs" : "s need")} a look" : "";

        cli.Console.Out.WriteLine();
        cli.Console.Out.MarkupLine($"  {(failed > 0 ? $"[yellow bold]{Markup.Escape(name)} isn't ready yet[/]" : $"[green bold]{Markup.Escape(name)} is ready[/]")}[grey]{attention} in {CliConsole.FormatDuration(elapsed)}[/]");
    }

    /// <summary>What the steps left to the user, each under its title.</summary>
    /// <param name="setup">The bit setup command that does a failed step again, when the steps are bit new's.</param>
    public static void WriteToFinish(CliServices cli, StepRunner steps, string? setup = null)
    {
        var toFinish = steps.Reports.Where(r => r.Result is { FollowUp: not null, Status: StepStatus.Failed or StepStatus.Warning })
            .GroupBy(r => setup is not null && r.Result.Status is StepStatus.Failed && notInSetup.Contains(r.Id) is false ? setup : r.Result.FollowUp!).ToList();

        if (toFinish.Count > 0 || cli.HasNewPath)
        {
            cli.Console.Out.WriteLine();
            cli.Console.Out.MarkupLine("  [bold]To finish[/]");
        }

        foreach (var group in toFinish)
        {
            cli.Console.Out.MarkupLine($"  [grey]{Markup.Escape(string.Join(", ", group.Select(r => r.Result.Title)))}:[/]");
            cli.Console.Commands(group.Key);
        }

        if (cli.HasNewPath)
        {
            cli.Console.Out.MarkupLine("  Open a new terminal, which finds the tools bit has just installed.");
        }
    }

    public static void WriteLog(CliServices cli, bool failed)
    {
        cli.Console.Out.WriteLine();

        if (cli.Log.FilePath is not null)
        {
            cli.Console.Out.MarkupLine($"  [grey]Log[/]        {Markup.Escape(cli.Log.FilePath)}");
        }

        if (failed && cli.Telemetry.ErrorId is { } errorId)
        {
            cli.Console.Out.MarkupLine($"  [grey]Error ID[/]   {errorId}  [grey]quote it in an issue to find this run[/]");
        }
    }

    public static string? ReadSeedPassword(string readme) => SeedPasswordRegex().Match(readme) is { Success: true } match ? match.Groups["password"].Value : null;

    [System.Text.RegularExpressions.GeneratedRegex(@"password is \*\*`(?<password>[^`]+)`\*\*", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex SeedPasswordRegex();
}
