using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Bit.Cli.Telemetry;
using Bit.Cli.Templates;
using Bit.Cli.Tools;
using Bit.Cli.Trust;
using Spectre.Console;

namespace Bit.Cli.Projects;

public sealed record PlaywrightDriver(string Node, string Cli, string? Version);

public sealed class RunningProject
{
    public string? DashboardUrl { get; init; }

    public string? AppUrl { get; init; }

    public required Func<bool, Task> StopAsync { get; init; }

    public Task? Exited { get; init; }
}

public sealed partial class ProjectSteps(CliServices cli, ProjectContext project)
{
    public const string DevelopmentCertificateSubject = "CN=AppCertificate, OU=Development";

    private IProcessRunner Runner => cli.Runner;

    private Dictionary<string, string?> GitWithoutAutoMaintenance => GitSettings(("maintenance.auto", "false"), ("gc.auto", "0"));

    /// <summary>Settings for the git one process runs, after those this process was given the same way.</summary>
    private Dictionary<string, string?> GitSettings(params (string Key, string Value)[] settings)
    {
        var inherited = int.TryParse(cli.Environment.GetVariable("GIT_CONFIG_COUNT"), out var count) && count > 0 ? count : 0;
        var variables = new Dictionary<string, string?> { ["GIT_CONFIG_COUNT"] = $"{inherited + settings.Length}" };

        foreach (var (index, (key, value)) in settings.Index())
        {
            variables[$"GIT_CONFIG_KEY_{inherited + index}"] = key;
            variables[$"GIT_CONFIG_VALUE_{inherited + index}"] = value;
        }

        return variables;
    }

    private IEnumerable<string> BuildProperties => project.BuildProperties.Select(p => $"-p:{p}");

    private bool migrationAdded;

    public Task<StepResult> AppCertificateAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        if (System.IO.Directory.Exists(project.ServerApiDirectory) is false)
            return Task.FromResult(StepResult.Skipped("Skipped the app certificate", "the project has no Server.Api folder"));

        WriteDevelopmentCertificate(project.ServerApiDirectory);

        return Task.FromResult(ReplaceSampleVapidKeys(project.Directory)
            ? StepResult.Succeeded("Created a unique app certificate and web push keys", "development only")
            : StepResult.Succeeded("Created a unique app certificate", "development only"));
    }

    public static void WriteDevelopmentCertificate(string directory) => Keys.AppCertificates.Write(directory, Keys.AppCertificates.ActiveName, Keys.AppCertificates.CreateDevelopment());

    /// <summary>
    /// Gives the project a web push key pair of its own in every appsettings file that has the template's sample pair, which
    /// every other project created from the template shares. False when no file has it, as without the notification option.
    /// </summary>
    public static bool ReplaceSampleVapidKeys(string projectDirectory)
    {
        var sample = Keys.VapidKeys.Sample;

        var files = System.IO.Directory.EnumerateFiles(Path.Combine(projectDirectory, "src"), "appsettings*.json", SearchOption.AllDirectories)
            .Where(file => file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj" or "node_modules") is false)
            .Select(file => (Path: file, Text: File.ReadAllText(file)))
            .Where(file => file.Text.Contains(sample.PublicKey, StringComparison.Ordinal) || file.Text.Contains(sample.PrivateKey, StringComparison.Ordinal))
            .ToList();

        if (files.Count == 0)
            return false;

        var keys = Keys.VapidKeys.Create();

        foreach (var file in files)
        {
            AtomicFile.WriteAllText(file.Path, file.Text.Replace(sample.PublicKey, keys.PublicKey, StringComparison.Ordinal).Replace(sample.PrivateKey, keys.PrivateKey, StringComparison.Ordinal));
        }

        return true;
    }

    public Task<StepResult> GitAsync(Action<string> progress, CancellationToken cancellationToken) => GitAsync("bit new", [], cancellationToken);

    /// <param name="command">The command that made the project, for the first commit's message.</param>
    /// <param name="tracked">The files git tracked in the project this one was copied from, which it adds even when .gitignore ignores them.</param>
    public async Task<StepResult> GitAsync(string command, IReadOnlyCollection<ProjectFile> tracked, CancellationToken cancellationToken)
    {
        const string title = "Couldn't set up git";
        var message = $"Create {project.Name} with {command}";
        var followUp = InProject("git init -b main", "git add -A", $"git commit -m \"{message}\"");

        if (Runner.FindExecutable("git") is null)
            return StepResult.Failed(title, "git isn't installed", followUp, resultCode: "tool.git.missing");

        var parentRepository = await Git(["rev-parse", "--show-toplevel"], cancellationToken, Path.GetDirectoryName(project.Directory));

        // A project's paths go past Windows' 260 characters; the setting stays in the repository that holds them, not in the user's git configuration
        if (parentRepository.Succeeded && IsHomeDirectory(parentRepository.Output.Trim()) is false)
        {
            if (cli.Environment.IsWindows)
            {
                await Git(["config", "core.longpaths", "true"], cancellationToken, Path.GetDirectoryName(project.Directory));
            }

            return StepResult.Skipped("Skipped git", $"the project is inside {parentRepository.Output.Trim()}, an existing repository") with { Hint = "For a repository of its own, run git init -b main in its folder." };
        }

        var init = await Git(["init", "-b", "main"], cancellationToken);

        if (init.Succeeded is false)
        {
            init = await Git(["init"], cancellationToken);

            if (init.Succeeded)
            {
                await Git(["symbolic-ref", "HEAD", "refs/heads/main"], cancellationToken);
            }
        }

        if (init.Succeeded is false)
            return StepResult.FromProcess(init, "", title, followUp);

        if (cli.Environment.IsWindows)
        {
            await Git(["config", "core.longpaths", "true"], cancellationToken);
        }

        // dotnet new drops the hooks' executable bit and Windows doesn't record it, and git on macOS and Linux skips a hook without it
        GitHooks.MakeExecutable(project.Directory);
        var added = await Git(["add", "-A"], cancellationToken);

        if (added.Succeeded is false)
            return StepResult.FromProcess(added, "", title, followUp);

        if (GitHooks.Shims.Select(shim => $"{GitHooks.Folder}/{shim}").Where(shim => File.Exists(Path.Combine(project.Directory, shim))).ToArray() is { Length: > 0 } shims)
        {
            await Git(["add", "--chmod=+x", "--", .. shims], cancellationToken);
        }

        await AddAsync(["-f"], tracked);
        await AddAsync(["-f", "--chmod=+x"], tracked.Where(file => file.IsExecutable));

        var commit = await Git(["commit", "-q", "-m", message], cancellationToken);
        string? identity = null;
        var fromGitHub = false;

        if (commit.Succeeded is false && (commit.Output.Contains("user.email", StringComparison.Ordinal) || commit.Output.Contains("Please tell me who you are", StringComparison.Ordinal)))
        {
            // The GitHub account gh is signed in to, with its private no-reply address, which the push makes public anyway; else the user name
            var github = await GitHubIdentityAsync(cancellationToken);
            fromGitHub = github is not null;
            var name = github?.Name ?? cli.Environment.GetVariable("USERNAME") ?? cli.Environment.GetVariable("USER") ?? Path.GetFileName(cli.Environment.HomeDirectory.TrimEnd('/', '\\'));
            var email = github?.Email ?? $"{(GitEmailRegex().Replace(name, ".").Trim('.') is { Length: > 0 } local ? local : "user")}@users.invalid";
            await Git(["config", "user.name", name], cancellationToken);
            await Git(["config", "user.email", email], cancellationToken);
            commit = await Git(["commit", "-q", "-m", message], cancellationToken);
            identity = $"{name} <{email}>";
        }

        if (commit.Succeeded is false)
            return StepResult.FromProcess(commit, "", title, followUp);

        project.GitReady = true;

        return identity switch
        {
            null => StepResult.Succeeded("Initialized git", "main"),
            _ when fromGitHub => StepResult.Succeeded("Initialized git", $"main, committed as {identity}", "git didn't know your name, so this repository uses your GitHub account's, with GitHub's private no-reply address"),
            _ => StepResult.Succeeded("Initialized git", $"main, committed as {identity}", "git didn't know your name, so this repository uses your user name; change it with git config user.name and user.email")
        };

        async Task AddAsync(string[] options, IEnumerable<ProjectFile> files)
        {
            // A command line has no room for thousands of paths
            if (string.Join('\0', files.Select(file => file.Path)) is { Length: > 0 } paths)
            {
                await Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["--literal-pathspecs", "add", .. options, "--pathspec-from-file=-", "--pathspec-file-nul"], StandardInput = paths, WorkingDirectory = project.Directory, Timeout = TimeSpan.FromMinutes(5) }, cancellationToken);
            }
        }
    }

    /// <summary>
    /// The login of the github.com account gh is signed in to, and its private no-reply address (See
    /// https://docs.github.com/en/account-and-profile/setting-up-and-managing-your-personal-account-on-github/managing-email-preferences/setting-your-commit-email-address);
    /// null when gh isn't signed in.
    /// </summary>
    private async Task<(string Name, string Email)?> GitHubIdentityAsync(CancellationToken cancellationToken)
    {
        if (await IsSignedInToGitHubAsync(cancellationToken) is false)
            return null;

        var user = await Gh(["api", "user", "--hostname", "github.com", "--jq", ".id,.login"], cancellationToken);

        return user.Succeeded && user.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is [var id, var login] && long.TryParse(id, out _)
            ? (login, $"{id}+{login}@users.noreply.github.com")
            : null;
    }

    /// <summary>A home folder kept in git, such as for its dotfiles, isn't the repository of the projects in it.</summary>
    private bool IsHomeDirectory(string folder) => string.Equals(RealPath.Of(folder), RealPath.Of(cli.Environment.HomeDirectory), cli.Environment.IsLinux ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    public Task<StepResult> GitHooksAsync(Action<string> progress, CancellationToken cancellationToken) => GitHooks.SetUpAsync(cli, project.Directory, cancellationToken);

    public async Task<StepResult> SdkAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        if (TemplateRequirements.FromProject(project).Sdk is not { } required)
            return StepResult.Skipped("Skipped the .NET SDK check", "the project has no global.json");

        if (await ToolCatalog.ResolveSdkAsync(Runner, project.Directory, cancellationToken) is { } version)
            return StepResult.Succeeded("The .NET SDK is ready", version);

        return StepResult.Failed("The project's .NET SDK isn't installed", $"global.json asks for {(required.Pinned ? "exactly " : "")}{required.Version}",
            InProject("bit setup"), resultCode: "sdk.missing");
    }

    public async Task<StepResult> ContainerRuntimeAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        if (await ToolCatalog.ContainerRuntimeAsync(Runner, cli.Environment, cancellationToken) is not { } runtime)
            return StepResult.Skipped("Skipped the container runtime", "neither Docker nor Podman answers");

        var name = runtime is "podman" ? "Podman" : "Docker";
        string[] arguments = ["user-secrets", "set", "DcpPublisher:ContainerRuntime", runtime, "--project", project.AppHostDirectory];
        var result = await Dotnet(arguments, cancellationToken, progress, TimeSpan.FromMinutes(2));

        return StepResult.FromProcess(result, $"Aspire runs the containers on {name}", $"Couldn't tell Aspire to use {name}",
            DotnetInProject(arguments), "kept in the AppHost's user secrets");
    }

    public Task<StepResult> WorkloadsAsync(Action<string> progress, CancellationToken cancellationToken)
        => WorkloadsAsync(Templates.Platforms.BuildSupport([Platform.Web]), [Templates.Platforms.WebAssemblyWorkload],
            [.. project.WebProjects.Select(web => Workloads.Arguments(web, "Configuration=Release"))], progress, cancellationToken);

    public Task<StepResult> NativeWorkloadsAsync(Action<string> progress, CancellationToken cancellationToken)
        => WorkloadsAsync(Templates.Platforms.NativeBuildSupport(project.Platforms), Templates.Platforms.NativeWorkloads(project.Platforms, cli.Environment.Os),
            [Workloads.Arguments(project.MauiProject)], progress, cancellationToken);

    private async Task<StepResult> WorkloadsAsync(string support, IReadOnlyList<string> needed, IReadOnlyList<string[]> checks, Action<string> progress, CancellationToken cancellationToken)
    {
        if (await MissingWorkloadsAsync(checks, cancellationToken) is { Count: 0 })
            return StepResult.Succeeded($"{support} is installed", string.Join(", ", needed));

        var followUp = DotnetInProject(["workload", "install", .. needed]);
        var needsAdministrator = cli.Environment.IsWindows && cli.Environment.IsElevated is false && AdministratorNeeds.DotnetNeedsIt(cli);

        // dotnet asks Windows for the permission itself when it runs without it
        if (needsAdministrator && cli.Administrator is null)
        {
            if (cli.AdministratorDeclined)
                return StepResult.Warning($"{support} wasn't installed", "administrator permission was declined", followUp);

            if (cli.HasTerminal is false)
                return StepResult.Warning($"{support} needs administrator rights", "run it in PowerShell as administrator", followUp);

            AdministratorNeeds.WriteNote(cli, [new(support)]);
            await SystemPrompts.GiveNoticeAsync(cli, AdministratorNeeds.Notice, progress, cancellationToken);
        }

        var administrator = needsAdministrator ? cli.Administrator : null;
        var result = await OutsideTheProjectAsync(folder => Dotnet(["workload", "install", .. needed], cancellationToken, progress, TimeSpan.FromMinutes(60), administrator, folder));

        if (result.Succeeded is false && cli.Environment.IsWindows is false && NeedsElevation(result.Output) && cli.Environment.IsElevated is false && cli.Runner.FindExecutable("sudo") is not null)
        {
            if (await AdministratorNeeds.SudoWorksAsync(cli, cancellationToken))
            {
                result = await OutsideTheProjectAsync(folder => Runner.RunAsync(new ProcessSpec
                {
                    FileName = "dotnet",
                    Arguments = ["workload", "install", .. needed],
                    WorkingDirectory = folder,
                    OnOutputLine = progress
                }.WithSudo(cli), cancellationToken));
            }
            else
            {
                return StepResult.Warning($"{support} needs sudo", string.Join(", ", needed), followUp.Replace("dotnet workload", "sudo dotnet workload", StringComparison.Ordinal));
            }
        }

        return StepResult.FromProcess(result, $"Installed {support}", $"Couldn't install {support}", followUp, string.Join(", ", needed));
    }

    private async Task<IReadOnlyList<string>?> MissingWorkloadsAsync(IReadOnlyList<string[]> checks, CancellationToken cancellationToken)
    {
        if (checks.Count == 0)
            return null;

        List<string> missing = [];

        foreach (var arguments in checks)
        {
            var result = await Dotnet(arguments, cancellationToken, null, TimeSpan.FromMinutes(5));

            if (result.Succeeded is false || Workloads.ParseMissing(result.Output) is not { } found)
                return null;

            missing.AddRange(found);
        }

        return missing;
    }

    public Task<StepResult> RestoreAsync(Action<string> progress, CancellationToken cancellationToken)
        => RestoreAsync(Path.GetFileName(project.WebSolutionFilter), "NuGet packages", progress, cancellationToken);

    public Task<StepResult> NativeRestoreAsync(Action<string> progress, CancellationToken cancellationToken)
        => RestoreAsync(Path.GetFileName(project.Solution), "the native apps' NuGet packages", progress, cancellationToken);

    public Task<StepResult> RestoreProjectAsync(string path, Action<string> progress, CancellationToken cancellationToken)
        => RestoreAsync(path, "NuGet packages", progress, cancellationToken);

    private async Task<StepResult> RestoreAsync(string path, string what, Action<string> progress, CancellationToken cancellationToken)
    {
        string[] arguments = ["restore", path, .. BuildProperties];
        var result = await Dotnet(arguments, cancellationToken, progress, TimeSpan.FromMinutes(30));
        return StepResult.FromProcess(result, $"Restored {what}", $"Couldn't restore {what}", DotnetInProject(arguments));
    }

    public async Task<StepResult> AndroidDependenciesAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        var (directories, detail) = await AndroidDirectoriesAsync(progress, cancellationToken);
        string[] arguments = ["build", project.MauiProject, "-t:InstallAndroidDependencies", "-f", $"{project.TargetFrameworkVersion}-android", "-p:AcceptAndroidSDKLicenses=True", .. directories];
        var followUp = DotnetInProject(arguments);
        var administrator = cli.Environment.IsWindows && AdministratorNeeds.AndroidSdkNeedsIt(cli.Environment) ? cli.Administrator : null;
        var result = administrator is null
            ? await Dotnet(arguments, cancellationToken, progress, TimeSpan.FromMinutes(60))
            : await WithAndroidInstallerAsync(directories, installer => administrator.RunAsync(installer with { OnOutputLine = progress }, cancellationToken));

        if (result.Succeeded is false && administrator is null && cli.Environment.IsWindows && cli.Environment.IsElevated is false && NeedsElevation(result.Output))
        {
            if (cli.AdministratorDeclined)
                return StepResult.Warning("The Android SDK and Java weren't installed", "administrator permission was declined", followUp);

            if (ToolInstaller.CanRunAsAdministrator(cli) is false)
                return StepResult.Warning("The Android SDK and Java need administrator rights", "run it in an elevated terminal", followUp);

            var install = new ToolAction
            {
                ToolId = "android",
                Title = "Install the Android SDK and Java",
                Commands = []
            };

            AdministratorNeeds.WriteNote(cli, [new("the Android SDK and Java")]);

            var elevated = await WithAndroidInstallerAsync(directories, installer => ToolInstaller.RunAsAdministratorAsync(cli, [install with { Commands = [installer] }], progress, cancellationToken));

            if (elevated.Declined)
                return StepResult.Warning("The Android SDK and Java weren't installed", "administrator permission was declined", followUp);

            return elevated.ExitCodes.TryGetValue(install.ToolId, out var exitCode) && exitCode == 0
                ? StepResult.Succeeded("Installed the Android SDK and Java", "as administrator")
                : StepResult.Failed("Couldn't install the Android SDK and Java", "as administrator", followUp, hint: ToolInstaller.AdministratorOutput(elevated.Log, install.Title));
        }

        return StepResult.FromProcess(result, "Installed the Android SDK and Java", "Couldn't install the Android SDK and Java", followUp, detail);
    }

    /// <summary>InstallAndroidDependencies stops without an Android SDK folder, and installs Java only into a folder it's given.</summary>
    private async Task<(string[] Arguments, string? Detail)> AndroidDirectoriesAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        var probe = await Dotnet(["build", project.MauiProject, "-t:GetAndroidDependencies", "-f", $"{project.TargetFrameworkVersion}-android", "-getProperty:AndroidSdkDirectory", "-getProperty:JavaSdkDirectory"], cancellationToken, progress, TimeSpan.FromMinutes(30));
        var found = NativeRun.ReadMSBuildProperties(probe.Output);
        List<string> arguments = [];
        List<string> detail = [];

        if (found.TryGetValue("AndroidSdkDirectory", out var sdk) && string.IsNullOrWhiteSpace(sdk))
        {
            var directory = cli.Environment.Os switch
            {
                HostOs.Windows => Path.Combine(cli.Environment.GetVariable("LOCALAPPDATA") ?? Path.Combine(cli.Environment.HomeDirectory, "AppData", "Local"), "Android", "Sdk"),
                HostOs.MacOS => Path.Combine(cli.Environment.HomeDirectory, "Library", "Android", "sdk"),
                _ => Path.Combine(cli.Environment.HomeDirectory, "Android", "Sdk")
            };
            arguments.Add($"-p:AndroidSdkDirectory={directory}");
            detail.Add($"the SDK in {directory}");
        }

        if (found.TryGetValue("JavaSdkDirectory", out var java) && string.IsNullOrWhiteSpace(java))
        {
            // The only user folder where every .NET for Android version, on every OS, looks for a JDK
            var directory = Path.Combine(cli.Environment.HomeDirectory, "android-toolchain", "jdk");
            arguments.Add($"-p:JavaSdkDirectory={directory}");
            detail.Add($"Java in {directory}");
        }

        return ([.. arguments], detail.Count == 0 ? null : string.Join(", ", detail));
    }

    public async Task<StepResult> XcodeAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        var sdk = await Dotnet(["msbuild", project.MauiProject, $"-p:TargetFramework={project.TargetFrameworkVersion}-ios", "-getProperty:_XamarinSdkRootDirectory"], cancellationToken, progress, TimeSpan.FromMinutes(5));
        var sdkRoot = sdk.Succeeded ? sdk.OutputLines.Select(l => l.Trim()).LastOrDefault(Path.IsPathRooted) : null;
        var versions = sdkRoot is null ? null : Path.Combine(sdkRoot, "Versions.plist");
        var wanted = versions is not null && File.Exists(versions) ? RecommendedXcodeRegex().Match(File.ReadAllText(versions)) : null;

        if (wanted is not { Success: true })
            return StepResult.Skipped("Skipped the Xcode check", ".NET for iOS doesn't say which Xcode it wants");

        var xcode = await Runner.RunAsync(new ProcessSpec { FileName = "xcodebuild", Arguments = ["-version"], Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);
        var installed = xcode.Succeeded ? XcodeVersionRegex().Match(xcode.Output) : null;

        if (installed is not { Success: true })
            return StepResult.Skipped("Skipped the Xcode check", "Xcode isn't installed");

        var wantedVersion = wanted.Groups["version"].Value.Trim();
        var installedVersion = installed.Groups["version"].Value;

        return MajorMinor(installedVersion) == MajorMinor(wantedVersion)
            ? StepResult.Succeeded("Xcode matches .NET for iOS", $"Xcode {installedVersion}")
            : StepResult.Warning("Xcode doesn't match .NET for iOS", $"{installedVersion} here, {wantedVersion} wanted", hint: $"Get Xcode {wantedVersion} at https://developer.apple.com/download/all", resultCode: "xcode.mismatch");
    }

    public Task<StepResult> BuildAsync(Action<string> progress, CancellationToken cancellationToken)
        => BuildAsync(Path.GetFileName(project.WebSolutionFilter), "the web app", progress, cancellationToken);

    public Task<StepResult> BuildProjectAsync(string path, Action<string> progress, CancellationToken cancellationToken)
        => BuildAsync(path, Path.GetFileNameWithoutExtension(path), progress, cancellationToken);

    private async Task<StepResult> BuildAsync(string path, string what, Action<string> progress, CancellationToken cancellationToken)
    {
        string[] arguments = ["build", path, .. BuildProperties];
        var result = await Dotnet(arguments, cancellationToken, progress, TimeSpan.FromMinutes(60));
        string? detail = null;

        if (result is { Succeeded: false, NotFound: false, TimedOut: false } && DiagnosticCodes.Extract(result.Output, int.MaxValue).Any(c => c.StartsWith("RZ", StringComparison.Ordinal)))
        {
            await Dotnet(["build-server", "shutdown", "--vbcscompiler"], cancellationToken, progress, TimeSpan.FromMinutes(2));
            result = await Dotnet(arguments, cancellationToken, progress, TimeSpan.FromMinutes(60));
            detail = "on a second try, after restarting the C# compiler server";
        }

        return StepResult.FromProcess(result, $"Built {what}", $"Couldn't build {what}",
            DotnetInProject(arguments), detail);
    }

    /// <param name="restored">Whether the packages are there, which the order of the usings and the rest of the code style need.</param>
    public async Task<StepResult> FormatAsync(bool restored, Action<string> progress, CancellationToken cancellationToken)
    {
        // The white space is what ci.yml's "Verify formatting" checks: every file, those of projects the style couldn't load
        // included, such as the indentation the template engine leaves where it removed a line inside a method.
        string[][] formats = [.. restored ? [["format", "style", Path.GetFileName(project.Solution), "--no-restore"]] : Array.Empty<string[]>(), ["format", "whitespace", "--folder", "."]];

        foreach (var arguments in formats)
        {
            var result = await Dotnet(arguments, cancellationToken, progress, TimeSpan.FromMinutes(30));

            if (result.Succeeded is false)
                return StepResult.FromProcess(result, "", "Couldn't format the code", DotnetInProject(arguments));
        }

        return StepResult.Succeeded("Formatted the code", await CommitAllAsync("Format the code with dotnet format", cancellationToken));
    }

    private bool HasMigrations => new ProjectMigrations(cli, project).MigrationFiles().Count > 0;

    public bool LacksInitialMigration => project.Database is not "Other" && System.IO.Directory.Exists(project.ServerApiDirectory) && HasMigrations is false;

    public Task<StepResult> MigrationAsync(Action<string> progress, CancellationToken cancellationToken) => MigrationAsync(format: true, progress, cancellationToken);

    public async Task<StepResult> MigrationAsync(bool format, Action<string> progress, CancellationToken cancellationToken)
    {
        if (project.Database is "Other")
            return StepResult.Skipped("Skipped the initial migration", "--database Other: add your provider, then your first migration");

        if (System.IO.Directory.Exists(project.ServerApiDirectory) is false)
            return StepResult.Skipped("Skipped the initial migration", "the project has no Server.Api folder");

        if (HasMigrations)
            return StepResult.Skipped("Skipped the initial migration", "the project already has migrations");

        var efTool = new ProjectMigrations(cli, project);
        var before = efTool.MigrationFiles();
        string[] arguments = ["migrations", "add", "Initial", "--output-dir", ProjectMigrations.MigrationsFolder];
        var result = await efTool.RunAsync(project.ServerApiDirectory, arguments, progress, cancellationToken);

        if (result.Succeeded is false)
            return StepResult.FromProcess(result, "", "Couldn't add the initial migration", efTool.FollowUp(project.ServerApiDirectory, arguments)) with { Attempt = efTool.Attempt(project.ServerApiDirectory, arguments) };

        migrationAdded = true;
        var formatted = format ? await efTool.FormatAsync(before, progress, cancellationToken) : null;
        var committed = await CommitPathAsync(Path.Combine(project.ServerApiDirectory, ProjectMigrations.MigrationsFolder), "Add the Initial EF Core migration", cancellationToken);
        var detail = $"{project.Database}, {committed ?? "not committed"}";

        return formatted is { Status: StepStatus.Warning }
            ? formatted with { Title = "Added the Initial migration, but couldn't format it", Detail = detail }
            : StepResult.Succeeded("Added the Initial migration", detail);
    }

    public RunningProject? Running { get; private set; }

    public Func<Uri, CancellationToken, Task<bool>> AliveProbe { get; init; } = IsAliveAsync;

    private string ServerWebDirectory => project.ServerWebDirectory;

    public Task<StepResult> AspireStartAsync(Action<string> progress, CancellationToken cancellationToken) => AspireStartAsync(keepRunning: false, progress, cancellationToken);

    public async Task<StepResult> AspireStartAsync(bool keepRunning, Action<string> progress, CancellationToken cancellationToken)
    {
        var skipped = keepRunning ? "Didn't start the project" : "Skipped Aspire's first start";
        const string failed = "Couldn't start the project with Aspire";
        var followUp = InProject("aspire start");

        if (System.IO.Directory.Exists(project.AppHostDirectory) is false)
            return StepResult.Skipped(skipped, "the project has no AppHost");

        if (Runner.FindExecutable("aspire") is null)
            return StepResult.Warning(skipped, "the Aspire CLI isn't installed", followUp);

        var containerProblem = await ContainerRuntimeProblemAsync(cancellationToken);

        if (containerProblem is { } problem && project.NeedsContainers)
            return StepResult.Warning(skipped, problem.Detail, followUp, problem.Fix);

        if (containerProblem is { } missing && keepRunning is false)
            return StepResult.Skipped(skipped, $"there are no containers to get ready: {missing.Detail}");

        // A first start that fails ends at once, so its limit only catches one that neither fails nor gets healthy. It is long
        // because a slow image pull is what the first start is there for, and the AI agent in the IDE can take it over meanwhile
        var limit = keepRunning ? TimeSpan.FromMinutes(30) : FirstStartLimit;
        var firstStart = Deadline.After(limit);

        var startTimeout = cli.Environment.GetVariable("ASPIRE_CLI_START_TIMEOUT") is null
            ? new Dictionary<string, string?> { ["ASPIRE_CLI_START_TIMEOUT"] = keepRunning ? "1200" : $"{(int)limit.TotalSeconds}" }
            : null;

        var runningBefore = await AppHostRunsAsync(cancellationToken);

        // Another aspire start would stop the one that runs, and bit would then stop its own
        if (runningBefore is true && keepRunning is false)
            return StepResult.Skipped(skipped, "the project is running");

        var stop = AspireSpec(["stop", "--apphost", project.AppHostDirectory, "--non-interactive"], _ => { }, TimeSpan.FromMinutes(5));
        int? started = null;
        var keep = runningBefore is not false;
        var stopChecked = false;
        var owner = AppHostOwner.Ours;

        // Another aspire start of the same AppHost, such as the AI agent's in the IDE, stops this one first, so bit stops only
        // the one it started
        async Task<ProcessResult?> StopOursAsync(bool detached = false)
        {
            stopChecked = true;
            owner = await AppHostOwnerAsync(started);

            return owner is not AppHostOwner.Ours || (detached && Runner.StartDetached(stop))
                ? null
                : await Runner.RunAsync(stop with { OnOutputLine = progress }, CancellationToken.None);
        }

        var takenOver = StepResult.Succeeded("Another aspire start took the project over", "bit left it running");

        using var terminalClosed = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ =>
        {
            if (keep is false && stopChecked is false)
            {
                StopOursAsync(detached: cli.Environment.IsWindows).Wait(TimeSpan.FromSeconds(cli.Environment.IsWindows ? 4 : 60));
            }
        });

        try
        {
            var start = await Aspire(["start", "--apphost", project.AppHostDirectory, "--non-interactive", "--format", "Json"], progress, keepRunning ? TimeSpan.FromMinutes(30) : limit + TimeSpan.FromMinutes(1), cancellationToken, startTimeout);

            if (start.Succeeded is false)
                return StepResult.FromProcess(start, "", failed, followUp) with { Status = StepStatus.Warning };

            started = AppHostPid(start.Output);
            keep = false;

            var appHost = string.Join('\n', ProjectContext.FilesUnder(project.AppHostDirectory, "*.cs").Select(ProjectContext.ReadText));
            var websGiven = project.Parts.ServerWeb.Count > 0;
            var webResources = project.ServerWebProjects.Select(web => AspireResource(appHost, web, websGiven ? null : "serverweb", project.AppHostDirectory)).ToList();
            var webResource = webResources[0] ?? (websGiven ? null : "serverweb");

            foreach (var resource in webResources.Append(AspireResource(appHost, project.ServerApiProject, project.Parts.ServerApi is null ? "serverapi" : null, project.AppHostDirectory)).OfType<string>().Distinct(StringComparer.Ordinal))
            {
                if (await WaitUntilHealthyAsync(resource, containerProblem is null, keepRunning ? Deadline.After(limit) : firstStart, limit, progress, cancellationToken) is { } reason)
                {
                    await StopOursAsync();

                    return owner is AppHostOwner.Replaced
                        ? takenOver
                        : StepResult.Warning($"Aspire started, {resource} didn't get healthy", reason, followUp, keepRunning ? null : ImagesStay);
                }
            }

            // The servers can be healthy long before the containers they don't wait for have their images
            if (keepRunning is false && await WaitUntilContainersStartAsync(firstStart, limit, progress, cancellationToken) is { } late)
            {
                await StopOursAsync();
                return owner is AppHostOwner.Replaced ? takenOver : StepResult.Warning("Aspire started, but not every container did", late, followUp, ImagesStay);
            }

            if (keepRunning is false)
            {
                var stopped = await StopOursAsync();

                if (owner is AppHostOwner.Replaced)
                    return takenOver;

                if (stopped is { Succeeded: false })
                    return StepResult.FromProcess(stopped, "", "Started the project with Aspire, but couldn't stop it", InProject("aspire stop")) with { Status = StepStatus.Warning };

                return StepResult.Succeeded("Started and stopped the project with Aspire", hint: "its images and builds are ready, so the IDE starts it fast");
            }

            Running = new RunningProject
            {
                DashboardUrl = DashboardUrlRegex().Match(start.Output) is { Success: true } dashboard ? dashboard.Groups["url"].Value : null,
                AppUrl = (webResource is null ? null : await AspireResourceUrlAsync(webResource, cancellationToken)) ?? ReadLaunchUrl(ServerWebDirectory),
                StopAsync = async detached =>
                {
                    if (detached is false || Runner.StartDetached(stop) is false)
                    {
                        await Runner.RunAsync(stop, CancellationToken.None);
                    }
                }
            };

            keep = true;

            var noAddress = Running.AppUrl is null
                ? $"bit doesn't know the app's address: {(webResources[0] is { } known ? $"Aspire names none for {known}" : $"the AppHost has no resource of {project.Relative(project.ServerWebProjects[0])}")}, and its launchSettings.json has none.{(project.Template is null ? " --server-web names Server.Web's .csproj." : "")}"
                : null;

            return containerProblem is { } absent
                ? StepResult.Succeeded("Started the project with Aspire", "without its containers", $"{absent.Detail}, so Keycloak, Mailpit and the other containers aren't running.{(absent.Fix is null ? "" : $" {absent.Fix}")}{(noAddress is null ? "" : $" {noAddress}")}")
                : StepResult.Succeeded("Started the project with Aspire", hint: noAddress);
        }
        finally
        {
            if (keep is false && stopChecked is false)
            {
                // After Ctrl+C bit has ten seconds, which aspire stop can take longer than
                await StopOursAsync(detached: cancellationToken.IsCancellationRequested);
            }
        }
    }

    private const string ImagesStay = "The images it downloaded stay, so the next start goes on from there.";

    /// <summary>How long bit new and bit setup wait on the project's first start before they stop it.</summary>
    public TimeSpan FirstStartLimit { get; init; } = TimeSpan.FromMinutes(30);

    private enum AppHostOwner
    {
        Ours,
        Replaced,
        Gone
    }

    /// <summary>
    /// Whether the AppHost bit's aspire start started still runs: Ours when it does, or when bit can't tell, Replaced when another
    /// start of the same AppHost runs instead, and Gone when none runs.
    /// </summary>
    private async Task<AppHostOwner> AppHostOwnerAsync(int? started)
    {
        if (started is null)
            return AppHostOwner.Ours;

        var ps = await Runner.RunAsync(AspireSpec(["ps", "--format", "Json", "--non-interactive"], _ => { }, TimeSpan.FromMinutes(1)), CancellationToken.None);

        if (ps.Succeeded is false)
            return AppHostOwner.Ours;

        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(ps.Output) ? "[]" : ps.Output);

            if (document.RootElement.ValueKind is not JsonValueKind.Array)
                return AppHostOwner.Ours;

            var running = document.RootElement.EnumerateArray()
                .Where(e => e.ValueKind is JsonValueKind.Object && Text(e, "appHostPath") is { } path && path.StartsWith(project.AppHostDirectory, StringComparison.OrdinalIgnoreCase))
                .Select(e => Number(e, "appHostPid"))
                .ToList();

            return running.Count == 0 ? AppHostOwner.Gone : running.Contains(started) ? AppHostOwner.Ours : AppHostOwner.Replaced;
        }
        catch (JsonException)
        {
            return AppHostOwner.Ours;
        }
    }

    private static int? AppHostPid(string startOutput)
    {
        var first = startOutput.IndexOf('{');
        var last = startOutput.LastIndexOf('}');

        if (first < 0 || last <= first)
            return null;

        try
        {
            using var document = JsonDocument.Parse(startOutput[first..(last + 1)]);
            return document.RootElement.ValueKind is JsonValueKind.Object ? Number(document.RootElement, "appHostPid") : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>dotnet run opens each server to the network when its launchSettings.json has a wildcard address, which Aspire leaves out.</summary>
    public async Task GiveFirewallNoticeAsync(CancellationToken cancellationToken)
    {
        string[] servers = [.. project.IsApiStandalone ? [project.ServerApiProject] : Array.Empty<string>(), .. project.ServerWebProjects];

        foreach (var server in servers)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(server))!;
            var name = Path.GetFileNameWithoutExtension(server);

            if (ReadLaunchUrls(directory)?.Any(WildcardHostRegex().IsMatch) is not true)
                continue;

            await SystemPrompts.GiveFirewallNoticeAsync(cli, name, program => program.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && program.EndsWith($"{Path.DirectorySeparatorChar}{name}.exe", StringComparison.OrdinalIgnoreCase),
                "Cancel is fine, unless other devices on your network open the app.", cancellationToken);
        }
    }

    public async Task<StepResult> DotnetRunAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        const string skipped = "Didn't start the project";
        var websGiven = project.Parts.ServerWeb.Count > 0;
        List<Server> servers = [.. project.ServerWebProjects.Select(web => new Server(Path.GetDirectoryName(web)!, websGiven ? web : Path.GetDirectoryName(web)!, "--server-web", websGiven))];

        if (project.IsApiStandalone)
        {
            servers.Insert(0, new Server(project.ServerApiDirectory, project.Parts.ServerApi ?? project.ServerApiDirectory, "--server-api", project.Parts.ServerApi is not null));
        }

        if (servers.FirstOrDefault(server => System.IO.Directory.Exists(server.Directory) is false) is { } absent)
            return StepResult.Skipped(skipped, $"{project.Relative(absent.Directory)} isn't there") with { Hint = project.Template is null ? $"{absent.Option} names the server's .csproj when it's somewhere else." : null };

        if (servers.FirstOrDefault(server => ReadLaunchUrl(server.Directory) is null) is { } missing)
            return StepResult.Skipped(skipped, $"{Path.GetFileName(missing.Directory)} has no URL in its launchSettings.json");

        var running = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var runs = new List<Task<ProcessResult?>>();

        async Task StopAsync()
        {
            await running.CancelAsync();
            await Task.WhenAny(Task.WhenAll(runs), Task.Delay(TimeSpan.FromSeconds(3), CancellationToken.None));
        }

        foreach (var server in servers)
        {
            var url = ReadLaunchUrl(server.Directory)!;
            var run = RunUntilStoppedAsync(new ProcessSpec
            {
                FileName = "dotnet",
                Arguments = ["run", "--project", server.Run, .. migrationAdded || server.Given ? Array.Empty<string>() : ["--no-build"], .. project.BuildProperties.Select(p => $"--property:{p}")],
                WorkingDirectory = project.Directory,
                Environment = new Dictionary<string, string?> { ["DOTNET_NOLOGO"] = "1" }
            }, running.Token);

            runs.Add(run);

            if (await WaitUntilAliveAsync(new Uri(url), new Uri(new Uri(url), "alive"), run, progress, cancellationToken) is { } reason)
            {
                await StopAsync();
                running.Dispose();
                return StepResult.Warning($"Couldn't start {Path.GetFileName(server.Directory)}", reason, InProject("bit run"));
            }
        }

        Running = new RunningProject { AppUrl = ReadLaunchUrl(ServerWebDirectory), StopAsync = _ => StopAsync(), Exited = Task.WhenAny(runs) };
        return StepResult.Succeeded("Started the project", Running.AppUrl);
    }

    private sealed record Server(string Directory, string Run, string Option, bool Given);

    private async Task<ProcessResult?> RunUntilStoppedAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        try
        {
            return await Runner.RunAsync(spec, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<string?> WaitUntilAliveAsync(Uri url, Uri alive, Task<ProcessResult?> run, Action<string> progress, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddMinutes(10);

        progress($"Waiting for {url}");

        while (DateTime.UtcNow < deadline)
        {
            if (run.IsCompleted)
                return await run is { } result ? DiagnosticCodes.FirstErrorLine(result.Output) ?? $"it exited with code {result.ExitCode}" : "it was stopped";

            if (await AliveProbe(alive, cancellationToken))
                return null;

            await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
        }

        return "it didn't answer within 10 minutes";
    }

    private static async Task<bool> IsAliveAsync(Uri url, CancellationToken cancellationToken)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        try
        {
            using var response = await client.GetAsync(url, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception exp) when (exp is HttpRequestException || (exp is TaskCanceledException && cancellationToken.IsCancellationRequested is false))
        {
            return false;
        }
    }

    public static string? ReadLaunchUrl(string projectDirectory)
        => ReadLaunchUrls(projectDirectory) is [var url, ..] ? WildcardHostRegex().Replace(url, "://localhost") : null;

    private static string[]? ReadLaunchUrls(string projectDirectory)
    {
        var path = Path.Combine(projectDirectory, "Properties", "launchSettings.json");

        try
        {
            if (File.Exists(path) is false)
                return null;

            using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            if (document.RootElement.TryGetProperty("profiles", out var profiles) is false || profiles.ValueKind is not JsonValueKind.Object)
                return null;

            return profiles.EnumerateObject()
                .Select(profile => profile.Value)
                .Where(profile => profile.ValueKind is JsonValueKind.Object && Text(profile, "commandName") is "Project")
                .Select(profile => Text(profile, "applicationUrl"))
                .FirstOrDefault(urls => string.IsNullOrWhiteSpace(urls) is false)?
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        catch (Exception exp) when (exp is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task<string?> AspireResourceUrlAsync(string resource, CancellationToken cancellationToken)
    {
        var describe = await Aspire(["describe", resource, "--format", "json", "--apphost", project.AppHostDirectory, "--non-interactive", "--nologo"], _ => { }, TimeSpan.FromMinutes(1), cancellationToken);

        var urls = ReadJson(describe.Output, root => root.TryGetProperty("resources", out var all) && all.ValueKind is JsonValueKind.Array
            ? all.EnumerateArray()
                .Where(r => Text(r, "name") == resource || Text(r, "displayName") == resource)
                .SelectMany(r => r.TryGetProperty("urls", out var list) && list.ValueKind is JsonValueKind.Array ? list.EnumerateArray() : Enumerable.Empty<JsonElement>())
                .Where(u => u.TryGetProperty("isInternal", out var isInternal) is false || isInternal.ValueKind is not JsonValueKind.True)
                .Select(u => Text(u, "url"))
                .OfType<string>()
                .Where(u => u.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                .ToList()
            : null) ?? [];

        return urls.FirstOrDefault(u => u.StartsWith("https:", StringComparison.OrdinalIgnoreCase)) ?? urls.FirstOrDefault();
    }

    private async Task<(string Detail, string? Fix)?> ContainerRuntimeProblemAsync(CancellationToken cancellationToken)
    {
        var doctor = await Aspire(["doctor", "--format", "json", "--non-interactive", "--nologo"], _ => { }, TimeSpan.FromMinutes(2), cancellationToken);
        var checks = ReadJson(doctor.Output, root => root.TryGetProperty("checks", out var all) && all.ValueKind is JsonValueKind.Array
            ? all.EnumerateArray().Where(c => Text(c, "category") is "container").Select(c => (Status: Text(c, "status"), Message: Text(c, "message"), Fix: Text(c, "fix"))).ToList()
            : null) ?? [];

        if (checks.Count == 0)
        {
            var docker = await Runner.RunAsync(new ProcessSpec { FileName = "docker", Arguments = ["info", "--format", "{{.ServerVersion}}"], Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);
            return docker.Succeeded ? null : ("Docker isn't running", null);
        }

        if (checks.Any(c => c.Status is "pass"))
            return null;

        var worst = checks.OrderBy(c => c.Status is "fail" ? 0 : 1).First();
        return (worst.Message ?? "Aspire can't use a container runtime", worst.Fix);
    }

    private async Task<string?> WaitUntilHealthyAsync(string resource, bool containersRun, Deadline deadline, TimeSpan limit, Action<string> progress, CancellationToken cancellationToken)
    {
        const int roundSeconds = 30;
        var maxRounds = Math.Max(1, (int)Math.Ceiling(limit.TotalSeconds / roundSeconds));
        const int unhealthyRuntimeRounds = 4;
        var runtimeUnhealthyRounds = 0;
        var pending = "";

        for (var round = 1; round <= maxRounds && (round == 1 || deadline.IsOver is false); round++)
        {
            var seconds = (int)Math.Clamp(Math.Ceiling(deadline.Left.TotalSeconds), 1, roundSeconds);
            var wait = await Aspire(["wait", resource, "--status", "healthy", "--timeout", $"{seconds}", "--apphost", project.AppHostDirectory, "--non-interactive"], _ => { }, TimeSpan.FromSeconds(seconds + 90), cancellationToken);

            if (wait.Succeeded)
                return null;

            var resources = (await DescribeAspireResourcesAsync(cancellationToken)).Where(r => containersRun || r.Type is not "Container").ToList();
            var failed = resources.Where(r => r.State is "FailedToStart" || (r.State is "Exited" or "Finished" && r.ExitCode is not (null or 0))).ToList();

            if (failed.Count > 0)
                return $"{Join(failed.Select(r => r.Name))} failed to start";

            if (wait.ExitCode is not AspireWaitTimedOut || wait.TimedOut)
                return DiagnosticCodes.FirstErrorLine(wait.Output) ?? $"aspire wait {resource} ended with exit code {wait.ExitCode}";

            var unhealthy = resources.Where(r => r.State is "RuntimeUnhealthy").ToList();
            runtimeUnhealthyRounds = unhealthy.Count > 0 ? runtimeUnhealthyRounds + 1 : 0;

            if (runtimeUnhealthyRounds >= unhealthyRuntimeRounds)
                return $"Aspire reports the container runtime of {Join(unhealthy.Select(r => r.Name))} as unhealthy";

            pending = Join(resources.Where(r => r.State is not "Running" || r.HealthStatus is not (null or "Healthy")).Take(4).Select(r => r.HealthStatus is null or "Healthy" ? $"{r.Name} {r.State}" : $"{r.Name} {r.State} ({r.HealthStatus})"));
            progress(pending.Length > 0 ? $"Waiting for {resource}: {pending}" : $"Waiting for {resource}");
        }

        var minutes = $"{limit.TotalMinutes:0} minute{(limit.TotalMinutes == 1 ? "" : "s")}";
        return pending.Length > 0 ? $"still waiting after {minutes} on {pending}" : $"not healthy after {minutes}";
    }

    /// <summary>Why a container hasn't started, or null once each one that starts on its own has.</summary>
    private async Task<string?> WaitUntilContainersStartAsync(Deadline deadline, TimeSpan limit, Action<string> progress, CancellationToken cancellationToken)
    {
        while (true)
        {
            var containers = (await DescribeAspireResourcesAsync(cancellationToken)).Where(r => r.Type is "Container").ToList();
            var failed = Join(containers.Where(r => r.State is "FailedToStart").Select(r => r.Name));
            var starting = Join(containers.Where(r => r.State is "Starting" or "Waiting").Select(r => r.Name));

            if (failed.Length > 0)
                return $"{failed} failed to start";

            if (starting.Length == 0)
                return null;

            if (deadline.IsOver)
                return $"still waiting after {limit.TotalMinutes:0} minutes on {starting}";

            progress($"Waiting for {starting}");
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
    }

    private const int AspireWaitTimedOut = 17;

    private async Task<IReadOnlyList<(string Name, string? Type, string? State, string? HealthStatus, int? ExitCode)>> DescribeAspireResourcesAsync(CancellationToken cancellationToken)
    {
        var describe = await Aspire(["describe", "--format", "json", "--apphost", project.AppHostDirectory, "--non-interactive", "--nologo"], _ => { }, TimeSpan.FromMinutes(1), cancellationToken);

        return ReadJson(describe.Output, root => root.TryGetProperty("resources", out var all) && all.ValueKind is JsonValueKind.Array
            ? all.EnumerateArray().Select(r => (Name: Text(r, "displayName") ?? Text(r, "name") ?? "?", Type: Text(r, "resourceType"), State: Text(r, "state"), HealthStatus: Text(r, "healthStatus"), ExitCode: r.TryGetProperty("exitCode", out var code) && code.ValueKind is JsonValueKind.Number ? code.GetInt32() : (int?)null)).ToList()
            : null) ?? [];
    }

    private static T? ReadJson<T>(string output, Func<JsonElement, T?> read) where T : class
    {
        var start = output.IndexOf('{');
        var end = output.LastIndexOf('}');

        if (start < 0 || end <= start)
            return null;

        try
        {
            using var document = JsonDocument.Parse(output[start..(end + 1)]);
            return read(document.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                return property.Value.ValueKind is JsonValueKind.String ? property.Value.GetString() : null;
        }

        return null;
    }

    private static int? Number(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                return property.Value.ValueKind is JsonValueKind.Number && property.Value.TryGetInt32(out var value) ? value : null;
        }

        return null;
    }

    private static string Join(IEnumerable<string> items) => string.Join(", ", items);

    public static string? AspireResource(string appHost, string projectFile, string? templateName, string? appHostDirectory = null)
    {
        var fileName = Path.GetFileName(projectFile);
        var typeName = NotInATypeNameRegex().Replace(Path.GetFileNameWithoutExtension(projectFile), "_");
        var added = AddProjectRegex().Matches(appHost).Select(m => (Name: m.Groups["name"].Value, Path: m.Groups["path"].Value.Replace('\\', '/'))).ToList();
        var referenced = appHostDirectory is null ? [] : ProjectContext.ProjectFilesIn(appHostDirectory)
            .SelectMany(host => ProjectReferenceRegex().Matches(ProjectContext.ReadText(host)))
            .Select(m => Path.GetFullPath(m.Groups["path"].Value.Replace('\\', '/'), appHostDirectory))
            .ToList();

        return (appHostDirectory is null
                ? added.FirstOrDefault(a => string.Equals(Path.GetFileName(a.Path), fileName, StringComparison.OrdinalIgnoreCase)).Name
                : added.FirstOrDefault(a => string.Equals(Path.GetFullPath(a.Path, appHostDirectory), Path.GetFullPath(projectFile), StringComparison.OrdinalIgnoreCase)).Name)
            ?? (referenced.Count == 0 || referenced.Contains(Path.GetFullPath(projectFile), StringComparer.OrdinalIgnoreCase) ? AddProjectTypeRegex().Matches(appHost).FirstOrDefault(m => m.Groups["type"].Value == typeName)?.Groups["name"].Value : null)
            ?? (templateName is not null && appHost.Contains($"\"{templateName}\"", StringComparison.Ordinal) ? templateName : null);
    }

    [GeneratedRegex(@"<ProjectReference\b[^>]*\bInclude\s*=\s*[""'](?<path>[^""']+\.csproj)[""']")]
    private static partial Regex ProjectReferenceRegex();

    [GeneratedRegex(@"AddProject\(\s*""(?<name>[^""]+)""\s*,\s*@?""(?<path>[^""]+\.csproj)""")]
    private static partial Regex AddProjectRegex();

    [GeneratedRegex(@"AddProject<\s*Projects\.(?<type>\w+)\s*>\(\s*""(?<name>[^""]+)""")]
    private static partial Regex AddProjectTypeRegex();

    [GeneratedRegex(@"[^A-Za-z0-9_]")]
    private static partial Regex NotInATypeNameRegex();

    private Task<ProcessResult> Aspire(string[] arguments, Action<string> progress, TimeSpan timeout, CancellationToken cancellationToken, IReadOnlyDictionary<string, string?>? environment = null)
    {
        return Runner.RunAsync(AspireSpec(arguments, progress, timeout, environment), cancellationToken);
    }

    /// <summary>Whether an AppHost of this project runs, or null when aspire ps doesn't say.</summary>
    private async Task<bool?> AppHostRunsAsync(CancellationToken cancellationToken)
    {
        var ps = await Runner.RunAsync(AspireSpec(["ps", "--format", "Json", "--non-interactive"], _ => { }, TimeSpan.FromMinutes(1)), cancellationToken);

        if (ps.Succeeded is false)
            return null;

        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(ps.Output) ? "[]" : ps.Output);
            return Strings(document.RootElement).Any(value => value.StartsWith(project.AppHostDirectory, StringComparison.OrdinalIgnoreCase));
        }
        catch (JsonException)
        {
            return null;
        }

        static IEnumerable<string> Strings(JsonElement element) => element.ValueKind switch
        {
            JsonValueKind.String => [element.GetString()!],
            JsonValueKind.Array => element.EnumerateArray().SelectMany(Strings),
            JsonValueKind.Object => element.EnumerateObject().SelectMany(property => Strings(property.Value)),
            _ => []
        };
    }

    private ProcessSpec AspireSpec(string[] arguments, Action<string> progress, TimeSpan timeout, IReadOnlyDictionary<string, string?>? environment = null)
    {
        return new ProcessSpec { FileName = "aspire", Arguments = arguments, WorkingDirectory = project.Directory, Environment = environment, OnOutputLine = progress, Timeout = timeout };
    }

    public Task<StepResult> TrustAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        var context = new TrustContext(cli.Environment, Runner);
        var outcomes = TrustWriters.All.Select(writer =>
        {
            var outcome = writer.Trust(context, project.Directory, beforeItsFirstRun: HasVsCodeExtension(writer));
            cli.Log.Write($"trust {outcome.Tool}: {outcome.Kind} {outcome.Detail}");
            return outcome;
        }).ToList();

        var trusted = outcomes.Where(o => o.Kind is TrustResultKind.Trusted or TrustResultKind.AlreadyTrusted).Select(o => o.Tool).ToList();
        var notes = outcomes.Where(o => o.Kind is TrustResultKind.Skipped or TrustResultKind.Failed).Select(o => $"{o.Tool}: {o.Detail}").ToList();

        if (trusted.Count == 0 && notes.Count == 0)
            return Task.FromResult(StepResult.Skipped("Skipped trust", "none of VS Code, Claude Code, Copilot CLI, Codex or Gemini CLI is installed"));

        var title = trusted.Count == 0 ? "Couldn't trust the folder" : $"Trusted for {string.Join(" · ", trusted)}";

        return Task.FromResult(notes.Count == 0
            ? StepResult.Succeeded(title)
            : StepResult.Warning(title, string.Join("; ", notes), hint: outcomes.Any(o => o.Tool is "VS Code" && o.Kind is not (TrustResultKind.Trusted or TrustResultKind.AlreadyTrusted))
                ? "Close VS Code and run bit trust in the project folder, or answer VS Code's trust prompt."
                : null));
    }

    private bool HasVsCodeExtension(TrustWriter writer) => writer switch
    {
        ClaudeCodeTrust => vsCodeExtensions.Contains(Extension.AiCatalog.Find("claude")!.ExtensionId),
        CodexTrust => vsCodeExtensions.Contains(Extension.AiCatalog.Find("codex")!.ExtensionId),
        _ => false
    };

    public async Task<StepResult> PlaywrightAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        const string title = "Installed Chromium for UI tests";

        if (FindPlaywrightDriver(project.Directory, cli.Environment.Os) is not { } driver)
            return StepResult.Skipped("Skipped Playwright's browser", "the UI tests weren't built");

        // Short in CI, where a hung download has to end and run again before the workflow's own time limit; a developer's connection can be slow.
        var limit = cli.Environment.IsCI ? TimeSpan.FromMinutes(5) : TimeSpan.FromMinutes(30);
        var install = new ProcessSpec { FileName = driver.Node, Arguments = [driver.Cli, "install", "chromium"], WorkingDirectory = project.Directory, OnOutputLine = progress, Timeout = limit };
        var result = await RunTwiceInCIAsync(install, cancellationToken);
        var detail = driver.Version is null ? null : $"Playwright {driver.Version}";

        if (result.Succeeded is false)
            return StepResult.FromProcess(result, "", "Couldn't install Playwright's Chromium", install.CommandLine);

        if (cli.Environment.IsLinux is false)
            return StepResult.Succeeded(title, detail);

        if (Runner.FindExecutable("apt-get") is null)
            return StepResult.Succeeded(title, detail, "Playwright installs the browsers' system libraries only with apt-get; if the UI tests can't start a browser, install them with your package manager.");

        // CI always runs it, for the fonts it brings too
        if (cli.Environment.IsCI is false && await AdministratorNeeds.HasBrowserLibrariesAsync(cli, cancellationToken))
            return StepResult.Succeeded(title, detail);

        var dependencies = install with { Arguments = [driver.Cli, "install-deps", "chromium"] };
        var followUp = "sudo " + dependencies.CommandLine;

        // bit can't end what sudo started, so the system's timeout runs beside it, as root too.
        if (cli.Environment.IsCI)
        {
            dependencies = dependencies with { FileName = "timeout", Arguments = ["--kill-after=30", $"{limit.TotalSeconds:0}", driver.Node, .. dependencies.Arguments], Timeout = limit + TimeSpan.FromMinutes(1) };
        }

        if (cli.Environment.IsElevated is false)
        {
            if (await AdministratorNeeds.SudoWorksAsync(cli, cancellationToken) is false)
                return StepResult.Warning(title, "its system libraries need sudo", followUp);

            dependencies = dependencies.WithSudo(cli);
        }

        var installed = await RunTwiceInCIAsync(dependencies, cancellationToken);
        return installed.Succeeded ? StepResult.Succeeded(title, detail) : StepResult.Warning(title, "its system libraries weren't installed", followUp);
    }

    private async Task<ProcessResult> RunTwiceInCIAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync(spec, cancellationToken);
        return result.Succeeded || cli.Environment.IsCI is false ? result : await Runner.RunAsync(spec, cancellationToken);
    }

    public static PlaywrightDriver? FindPlaywrightDriver(string projectDirectory, HostOs os)
    {
        var bin = Path.Combine(projectDirectory, "src", "Tests", "bin");

        if (System.IO.Directory.Exists(bin) is false)
            return null;

        foreach (var playwright in System.IO.Directory.EnumerateDirectories(bin, ".playwright", SearchOption.AllDirectories).OrderByDescending(System.IO.Directory.GetLastWriteTimeUtc))
        {
            var cliScript = Path.Combine(playwright, "package", "cli.js");
            var nodeDirectory = Path.Combine(playwright, "node");

            if (File.Exists(cliScript) is false || System.IO.Directory.Exists(nodeDirectory) is false)
                continue;

            var node = System.IO.Directory.EnumerateFiles(nodeDirectory, os is HostOs.Windows ? "node.exe" : "node", SearchOption.AllDirectories).FirstOrDefault();

            if (node is not null)
                return new PlaywrightDriver(node, cliScript, ReadPackageVersion(Path.Combine(playwright, "package", "package.json")));
        }

        return null;
    }

    /// <summary>Whether bit's own VS Code extension is in VS Code, so its bit tab opens in place of README.md.</summary>
    private bool hasBitExtension;

    /// <summary>The extensions VS Code has after the extensions step, so the folder is trusted for Claude Code and Codex before their first run.</summary>
    private readonly HashSet<string> vsCodeExtensions = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Claude Code, the extensions the project recommends, and bit's own from bit's package.</summary>
    public async Task<StepResult> VsCodeExtensionsAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        var recommended = await RecommendedExtensionsAsync(progress, cancellationToken);
        var installer = new Extension.ExtensionInstaller(cli);

        if (IdeLocator.FindVsCode(cli.Environment, Runner) is not { } code || installer.HasVsix is false)
            return recommended;

        var bit = await installer.InstallAsync(code, cancellationToken);
        hasBitExtension = bit is null || bit.Status is StepStatus.Succeeded;

        if (bit is null)
            return recommended;

        // A warning of either is what the user needs to see; with none, what was installed.
        return (recommended.Status, bit.Status) switch
        {
            (StepStatus.Warning, StepStatus.Warning) => recommended with { Detail = $"{recommended.Detail}; {bit.Title}" },
            (StepStatus.Warning, _) => recommended,
            (_, StepStatus.Warning) => bit,
            _ when recommended.Title.StartsWith("Installed ", StringComparison.Ordinal) => recommended with { Detail = $"{recommended.Detail}, bit" },
            _ => bit
        };
    }

    private async Task<StepResult> RecommendedExtensionsAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        string[] recommended = [.. ReadRecommendedExtensions(project.Directory).Prepend(Extension.AiCatalog.Find("claude")!.ExtensionId).Distinct(StringComparer.OrdinalIgnoreCase)];

        if (IdeLocator.FindVsCode(cli.Environment, Runner) is not { } code)
            return StepResult.Skipped("Skipped VS Code extensions", "VS Code isn't installed");

        var installed = await ListExtensionsAsync(code, cancellationToken);
        vsCodeExtensions.UnionWith(installed ?? []);
        var wanted = recommended.Where(id => installed?.Contains(id) is not true).ToList();

        if (installed is not null && wanted.Count == 0)
            return StepResult.Succeeded("Extensions already installed", $"{recommended.Length} recommended for VS Code");

        var missing = wanted;
        var builtIn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ProcessResult? last = null;

        for (var attempt = 0; attempt < 2 && missing.Count > 0; attempt++)
        {
            last = await Runner.RunAsync(new ProcessSpec { FileName = code.Executable, Arguments = InstallArguments(missing), OnOutputLine = progress, Timeout = TimeSpan.FromMinutes(15) }, cancellationToken);
            builtIn.UnionWith(BuiltInExtensionRegex().Matches(last.Output).Select(m => m.Groups["id"].Value));

            var now = await ListExtensionsAsync(code, cancellationToken) ?? [];
            missing = [.. missing.Where(id => now.Contains(id) is false && builtIn.Contains(id) is false)];
        }

        var added = wanted.Where(id => builtIn.Contains(id) is false && missing.Contains(id) is false).ToList();
        vsCodeExtensions.UnionWith(added);

        if (missing.Count > 0)
            return StepResult.Warning($"Couldn't install {missing.Count} VS Code extension{(missing.Count == 1 ? "" : "s")}", ExtensionNames(missing),
                $"{ProcessSpec.Quote(code.Executable)} {string.Join(' ', InstallArguments(missing))}", last is null ? null : DiagnosticCodes.FirstErrorLine(last.Output));

        return added.Count == 0
            ? StepResult.Succeeded("Extensions already installed", $"{recommended.Length} recommended for VS Code")
            : StepResult.Succeeded($"Installed {added.Count} VS Code extension{(added.Count == 1 ? "" : "s")}", ExtensionNames(added));
    }

    private async Task<HashSet<string>?> ListExtensionsAsync(Ide code, CancellationToken cancellationToken)
    {
        var listed = await Runner.RunAsync(new ProcessSpec { FileName = code.Executable, Arguments = ["--list-extensions"], Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);
        return listed.Succeeded ? listed.OutputLines.Select(l => l.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
    }

    private static string[] InstallArguments(IEnumerable<string> extensions) => [.. extensions.SelectMany(id => new[] { "--install-extension", id })];

    private static string ExtensionNames(IReadOnlyList<string> extensions)
        => string.Join(", ", extensions.Take(3).Select(id => id[(id.IndexOf('.') + 1)..])) + (extensions.Count > 3 ? $" and {extensions.Count - 3} more" : "");

    public static IReadOnlyList<string> ReadRecommendedExtensions(string projectDirectory)
    {
        var path = Path.Combine(projectDirectory, ".vscode", "extensions.json");

        if (File.Exists(path) is false)
            return [];

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            return document.RootElement.ValueKind is JsonValueKind.Object && document.RootElement.TryGetProperty("recommendations", out var recommendations) && recommendations.ValueKind is JsonValueKind.Array
                ? [.. recommendations.EnumerateArray().Where(e => e.ValueKind is JsonValueKind.String).Select(e => e.GetString()!.Trim()).Where(id => id.Contains('.')).Distinct(StringComparer.OrdinalIgnoreCase)]
                : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? ReadPackageVersion(string packageJson)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(packageJson));
            return document.RootElement.TryGetProperty("version", out var version) ? version.GetString() : null;
        }
        catch (Exception exp) when (exp is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Opens the project in an IDE. VS Code skips its Workspace Trust prompt for the folder bit trusted itself; a folder left
    /// untrusted, such as with bit setup --no-trust, keeps VS Code's own checks. VS Code opens the folder alone when bit's own
    /// extension is in it, whose bit tab opens itself in place of README.md.
    /// </summary>
    public async Task<StepResult> OpenIdeAsync(string ide, Action<string> progress, CancellationToken cancellationToken, bool isTrusted = true)
    {
        var found = IdeLocator.Find(ide, cli.Environment, Runner);

        if (found is null)
            return StepResult.Warning("Didn't open an IDE", $"{IdeLocator.Title(ide)} isn't installed");

        ProcessSpec spec = ide switch
        {
            IdeLocator.VsCode => new ProcessSpec
            {
                FileName = found.Executable,
                Arguments = [.. (isTrusted ? new[] { "--disable-workspace-trust" } : []), project.Directory, .. (hasBitExtension ? Array.Empty<string>() : [Path.Combine(project.Directory, "README.md")])]
            },
            IdeLocator.VisualStudio => new ProcessSpec { FileName = found.Executable, Arguments = [File.Exists(project.Solution) ? project.Solution : project.WebSolutionFilter] },
            _ => new ProcessSpec { FileName = found.Executable, Arguments = [File.Exists(project.Solution) ? project.Solution : project.Directory] }
        };

        if (ide is IdeLocator.VsCode)
        {
            var result = await Runner.RunAsync(spec with { Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);
            return result.Succeeded ? StepResult.Succeeded($"Opened {found.Name}") : StepResult.FromProcess(result, "", $"Couldn't open {found.Name}", spec.CommandLine);
        }

        return Runner.StartDetached(spec)
            ? StepResult.Succeeded($"Opened {found.Name}")
            : StepResult.Failed($"Couldn't open {found.Name}", $"{found.Executable} didn't start", spec.CommandLine);
    }

    private const string NotCommitted = "but git refused the commit";

    private async Task<string?> CommitAllAsync(string message, CancellationToken cancellationToken)
    {
        if (project.GitReady is false)
            return null;

        var status = await Git(["status", "--porcelain", "--untracked-files=no"], cancellationToken);

        if (status.Succeeded is false)
            return null;

        if (string.IsNullOrWhiteSpace(status.Output))
            return "nothing to change";

        var commit = await Git(["commit", "-q", "-a", "-m", message], cancellationToken);
        return commit.Succeeded ? "committed" : NotCommitted;
    }

    public async Task<bool> CanSignInToGitHubAsync(CancellationToken cancellationToken)
    {
        if (cli.HasTerminal is false || Runner.FindExecutable("gh") is null)
            return false;

        return await IsSignedInToGitHubAsync(cancellationToken) is false;
    }

    /// <summary>Signed in to github.com itself: a sign-in to a GitHub Enterprise host alone doesn't count.</summary>
    private async Task<bool> IsSignedInToGitHubAsync(CancellationToken cancellationToken)
    {
        return Runner.FindExecutable("gh") is not null && (await Gh(["auth", "status", "--hostname", "github.com"], cancellationToken)).Succeeded;
    }

    public Task<StepResult> GitHubSignInAsync(Action<string> progress, CancellationToken cancellationToken) => GitHubSignInAsync("bit goes on without the GitHub repo", progress, cancellationToken);

    private async Task<StepResult> GitHubSignInAsync(string withoutIt, Action<string> progress, CancellationToken cancellationToken)
    {
        // The gh of Ubuntu 24.04 and Debian 13 can't copy the code
        string[] copy = (await Gh(["auth", "login", "--help"], cancellationToken)).Output.Contains("--clipboard", StringComparison.Ordinal) ? ["--clipboard"] : [];
        using var signIn = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var codeShown = 0;

        var login = Runner.RunAsync(new ProcessSpec
        {
            FileName = "gh",
            Arguments = ["auth", "login", "--web", .. copy, "--git-protocol", "https", "--hostname", "github.com"],
            WorkingDirectory = ExistingDirectory,
            // gh asks whether git should use its sign-in, unless git does already; the user's own git settings change only after the sign-in
            Environment = GitSettings(("credential.https://github.com.helper", "!gh auth git-credential")),
            Timeout = TimeSpan.FromMinutes(15),
            OnOutputLine = line =>
            {
                if (OneTimeCodeRegex().Match(line) is not { Success: true } code || Interlocked.Exchange(ref codeShown, 1) is 1)
                    return;

                var copied = line.Contains("copied to clipboard", StringComparison.OrdinalIgnoreCase) ? " [grey](copied to the clipboard)[/]" : "";
                cli.Console.Out.MarkupLine($"    Enter [bold]{code.Value}[/]{copied} at {GitHubDevicePage}, which opens in your browser.");
                cli.Console.Out.MarkupLine($"    [grey]Press Esc to skip signing in; {Markup.Escape(withoutIt)}.[/]");
                ProjectRun.OpenInBrowser(cli, GitHubDevicePage);
            }
        }, signIn.Token);

        var skip = SkipRequested(signIn.Token);
        var skipped = await Task.WhenAny(login, skip) == skip && skip.IsCompletedSuccessfully;

        await signIn.CancelAsync();

        try
        {
            var result = await login;

            if (result.Succeeded)
            {
                await Gh(["auth", "setup-git", "--hostname", "github.com"], cancellationToken);
                return StepResult.Succeeded("Signed in to GitHub");
            }

            if (skipped is false)
                return StepResult.Warning("Not signed in to GitHub", "the sign-in didn't finish");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
        }

        return StepResult.Warning("Skipped signing in to GitHub", "you pressed Esc");
    }

    private const string GitHubDevicePage = "https://github.com/login/device";

    public Func<CancellationToken, Task> SkipRequested { get; init; } = WaitForEscapeAsync;

    private static async Task WaitForEscapeAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            if (Console.IsInputRedirected is false && Console.KeyAvailable && Console.ReadKey(intercept: true).Key is ConsoleKey.Escape)
                return;

            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        }
    }

    public async Task<StepResult> GitHubRepositoryAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        const string title = "Couldn't create the GitHub repo";
        string[] push = ["git push -u origin main", "gh repo edit --default-branch main"];
        string[] create = [$"gh repo create {project.Name} --private --source . --remote origin", "gh auth setup-git", .. push];
        var followUp = InProject(create);

        if (project.GitReady is false)
            return StepResult.Failed(title, "the project has no first commit to push", InProject(["git init -b main", "git add -A", $"git commit -m \"Create {project.Name} with bit new\"", .. create]), resultCode: "github.no-commit");

        if (Runner.FindExecutable("gh") is null)
            return StepResult.Failed(title, "the GitHub CLI isn't installed", followUp, resultCode: "tool.gh.missing", hint: "Install it from https://cli.github.com");

        if (await IsSignedInToGitHubAsync(cancellationToken) is false)
            return StepResult.Failed(title, "you aren't signed in to GitHub", $"gh auth login --web\n{followUp}", resultCode: "github.signin");

        var created = await Gh(["repo", "create", project.Name, "--private", "--source", ".", "--remote", "origin"], cancellationToken, progress);

        if (created.Succeeded is false)
            return StepResult.FromProcess(created, "", title, followUp);

        var lockedDown = await LockDownRepositoryAsync(cancellationToken);
        string[] lockDown = lockedDown ? [] : ["bit pipeline"];
        await Gh(["auth", "setup-git", "--hostname", "github.com"], cancellationToken);
        var pushed = await Git(["push", "-u", "origin", "main"], cancellationToken);

        if (pushed.Succeeded is false)
            return StepResult.FromProcess(pushed, "", lockedDown ? "Couldn't push to the GitHub repo" : "Couldn't push to the GitHub repo or lock down its pull requests and Dependabot alerts", InProject([.. push, .. lockDown]));

        var defaultBranch = await Gh(["repo", "edit", "--default-branch", "main"], cancellationToken);
        await Git(["remote", "set-head", "origin", "main"], cancellationToken);
        var url = await Gh(["repo", "view", "--json", "url", "--jq", ".url"], cancellationToken);
        var detail = url.Succeeded && url.Output.Trim().Length > 0 ? url.Output.Trim().Replace("https://", "", StringComparison.Ordinal) : "main pushed";

        if (defaultBranch.Succeeded is false && (await Gh(["repo", "view", "--json", "defaultBranchRef", "--jq", ".defaultBranchRef.name"], cancellationToken)).Output.Trim() is not "main")
            return StepResult.Warning("Created a private GitHub repo, but main isn't its default branch", detail, InProject(["gh repo edit --default-branch main", .. lockDown]), resultCode: "github.default-branch");

        if (lockedDown is false)
            return StepResult.Warning("Created a private GitHub repo, but couldn't lock down its pull requests and Dependabot alerts", detail, InProject(lockDown), resultCode: "github.settings");

        return StepResult.Succeeded("Created a private GitHub repo", detail);
    }

    private async Task<bool> LockDownRepositoryAsync(CancellationToken cancellationToken)
    {
        var login = await Gh(["api", "user", "--jq", ".login"], cancellationToken);
        var owner = login.Output.Trim();

        if (login.Succeeded is false || owner.Length == 0 || owner.Contains(' ', StringComparison.Ordinal))
            return false;

        var repository = $"repos/{owner}/{project.Name}";
        var settings = await Gh(["api", repository, .. Pipelines.PipelineSetup.RepositoryDefaults], cancellationToken);
        var alerts = await Gh(["api", "-X", "PUT", $"{repository}/vulnerability-alerts", "--silent"], cancellationToken);
        return settings.Succeeded && alerts.Succeeded;
    }

    private async Task<string?> CommitPathAsync(string path, string message, CancellationToken cancellationToken)
    {
        if (project.GitReady is false)
            return null;

        await Git(["add", "--", path], cancellationToken);
        var commit = await Git(["commit", "-q", "-m", message, "--", path], cancellationToken);
        return commit.Succeeded ? "committed" : NotCommitted;
    }

    private string InProject(params string[] commands) => ProcessSpec.CommandsIn(project.Directory, cli.Environment.Os, commands);

    private string DotnetInProject(IEnumerable<string> arguments) => ProcessSpec.DotnetIn(project.Directory, cli.Environment.Os, arguments);

    // Without it gh picks the host itself, such as a company's
    private static readonly Dictionary<string, string?> gitHubDotCom = new() { ["GH_HOST"] = "github.com" };

    private Task<ProcessResult> Gh(string[] arguments, CancellationToken cancellationToken, Action<string>? progress = null)
    {
        return Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = arguments, WorkingDirectory = ExistingDirectory, Environment = gitHubDotCom, OnOutputLine = progress, Timeout = TimeSpan.FromMinutes(5) }, cancellationToken);
    }

    /// <summary>The project's folder, or the current one while bit setup has yet to clone the project into it.</summary>
    private string ExistingDirectory => System.IO.Directory.Exists(project.Directory) ? project.Directory : cli.Environment.CurrentDirectory;

    /// <summary>
    /// Clones the project bit setup was given the address of into its folder. On github.com it first tries without git's
    /// prompts, which is all a public repository, or one git already has a sign-in for, needs. Only when GitHub refused it
    /// does it get git a sign-in: the GitHub CLI's, when it is signed in already and git just doesn't use it yet, or a new one
    /// in the browser, as git over HTTPS can't sign in to GitHub on its own on every OS; then it tries again. On any other
    /// host, and over SSH, git keeps the terminal, so it or its credential manager can ask.
    /// </summary>
    public async Task<StepResult> CloneAsync(RepositoryAddress repository, Action<string> progress, CancellationToken cancellationToken)
    {
        const string askForAccess = "If it's private, ask its owner to give your GitHub account access, then run this again.";
        var title = $"Couldn't clone {repository.Name}";
        var again = $"bit setup {repository.Url}";
        var parent = Path.GetDirectoryName(project.Directory)!;

        if (Runner.FindExecutable("git") is null)
            return StepResult.Failed(title, "git isn't installed", again, resultCode: "tool.git.missing", hint: "Install it from https://git-scm.com/downloads");

        System.IO.Directory.CreateDirectory(parent);

        if (repository.SignsInWithGitHubCli is false)
        {
            var cloned = await CloneAsync(repository, cli.HasTerminal, progress, cancellationToken);
            return cloned.Succeeded ? Cloned(repository) : CloneFailed(repository, cloned, title, again, hint: null);
        }

        var first = await CloneAsync(repository, prompts: false, progress, cancellationToken);

        if (first.Succeeded)
            return Cloned(repository);

        // A failure a sign-in can't fix, such as the network or a certificate, is reported as it is
        if (NoAccessRegex().IsMatch(first.Output) is false)
            return CloneFailed(repository, first, title, again, hint: null);

        if (await IsSignedInToGitHubAsync(cancellationToken))
        {
            await Gh(["auth", "setup-git", "--hostname", "github.com"], cancellationToken);
            var withGh = await CloneAsync(repository, prompts: false, progress, cancellationToken);

            return withGh.Succeeded ? Cloned(repository) : CloneFailed(repository, withGh, title, again, askForAccess);
        }

        if (await CanSignInToGitHubAsync(cancellationToken) is false)
            return CloneFailed(repository, first, title, $"gh auth login --web\ngh auth setup-git\n{again}", "If it's private, sign in to GitHub first.");

        var signIn = await GitHubSignInAsync("bit can't clone a private repository without it", progress, cancellationToken);

        if (signIn.Status is not StepStatus.Succeeded)
            return StepResult.Failed(title, "you didn't sign in to GitHub", $"gh auth login --web\ngh auth setup-git\n{again}", resultCode: "github.signin");

        var second = await CloneAsync(repository, prompts: false, progress, cancellationToken);

        return second.Succeeded ? Cloned(repository) : CloneFailed(repository, second, title, again, askForAccess);
    }

    private Task<ProcessResult> CloneAsync(RepositoryAddress repository, bool prompts, Action<string> progress, CancellationToken cancellationToken)
    {
        var environment = new Dictionary<string, string?>(GitWithoutAutoMaintenance);

        if (prompts is false)
        {
            // Fail instead of waiting for a password nobody can type, here or in Git Credential Manager's window
            environment["GIT_TERMINAL_PROMPT"] = "0";
            environment["GCM_INTERACTIVE"] = "never";
            // bit reads what git says when it can't clone
            environment["LC_ALL"] = "C";
        }

        return Runner.RunAsync(new ProcessSpec
        {
            FileName = "git",
            // A project's paths go past Windows' 260 characters, as GitAsync allows for a new one, in the clone's own configuration
            Arguments = cli.Environment.IsWindows ? ["clone", "--config", "core.longpaths=true", repository.Url, project.Directory] : ["clone", repository.Url, project.Directory],
            WorkingDirectory = Path.GetDirectoryName(project.Directory),
            Environment = environment,
            Interactive = prompts,
            OnOutputLine = prompts ? null : progress,
            Timeout = TimeSpan.FromMinutes(30)
        }, cancellationToken);
    }

    private StepResult Cloned(RepositoryAddress repository) => StepResult.Succeeded($"Cloned {repository.Name}", ProjectLocation.ForDisplay(cli.Environment.CurrentDirectory, project.Directory));

    private StepResult CloneFailed(RepositoryAddress repository, ProcessResult result, string title, string followUp, string? hint)
    {
        var failed = StepResult.FromProcess(result, "", title, followUp);

        // git copied the repository but couldn't check its files out: the folder is a clone already, so bit setup would find
        // it and stop at its missing solution; git's own recovery, then the setup, finishes it
        if (CheckoutFailedRegex().IsMatch(result.Output))
            return failed with
            {
                Detail = "git copied it but couldn't check its files out",
                FollowUp = InProject("git restore --source=HEAD :/", "bit setup"),
                ResultCode = "clone.checkout-failed"
            };

        return NoAccessRegex().IsMatch(result.Output)
            ? failed with { Detail = $"{repository.Host} didn't let this computer read {repository.Path}", Hint = hint ?? failed.Hint, ResultCode = "clone.no-access" }
            : failed;
    }

    [GeneratedRegex(@"checkout failed", RegexOptions.IgnoreCase)]
    private static partial Regex CheckoutFailedRegex();

    [GeneratedRegex(@"Repository not found|Authentication failed|could not read Username|terminal prompts disabled|Permission denied|returned error: 40[134]", RegexOptions.IgnoreCase)]
    private static partial Regex NoAccessRegex();

    private Task<ProcessResult> Git(string[] arguments, CancellationToken cancellationToken, string? workingDirectory = null)
    {
        return Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = workingDirectory ?? project.Directory, Environment = GitWithoutAutoMaintenance, Timeout = TimeSpan.FromMinutes(5) }, cancellationToken);
    }

    private Task<ProcessResult> Dotnet(string[] arguments, CancellationToken cancellationToken, Action<string>? progress, TimeSpan timeout, AdministratorSession? administrator = null, string? folder = null)
    {
        var spec = new ProcessSpec
        {
            FileName = "dotnet",
            Arguments = arguments,
            WorkingDirectory = folder ?? project.Directory,
            OnOutputLine = progress,
            Timeout = timeout,
            Environment = new Dictionary<string, string?> { ["DOTNET_NOLOGO"] = "1", ["MSBUILDTERMINALLOGGER"] = "off", ["DOTNET_CLI_UI_LANGUAGE"] = "en" }
        };

        return administrator is null ? Runner.RunAsync(spec, cancellationToken) : administrator.RunAsync(spec, cancellationToken);
    }

    private Task<T> WithAndroidInstallerAsync<T>(string[] directories, Func<ProcessSpec, Task<T>> run) => OutsideTheProjectAsync(folder =>
    {
        File.WriteAllText(Path.Combine(folder, "android.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
                <PropertyGroup>
                    <TargetFramework>{project.TargetFrameworkVersion}-android</TargetFramework>
                </PropertyGroup>
            </Project>
            """);

        return run(new ProcessSpec
        {
            FileName = "dotnet",
            Arguments = ["build", "android.csproj", "-t:InstallAndroidDependencies", "-p:AcceptAndroidSDKLicenses=True", "-noAutoResponse", "-p:ImportDirectoryBuildProps=false", "-p:ImportDirectoryBuildTargets=false", "-p:ImportDirectoryPackagesProps=false", .. directories],
            WorkingDirectory = folder,
            Timeout = TimeSpan.FromMinutes(60),
            Environment = new Dictionary<string, string?> { ["DOTNET_NOLOGO"] = "1", ["MSBUILDTERMINALLOGGER"] = "off", ["DOTNET_CLI_UI_LANGUAGE"] = "en" }
        });
    });

    /// <summary>Runs an install in an empty folder with the project's global.json alone, so no other file of the project says what gets installed on the machine.</summary>
    private async Task<T> OutsideTheProjectAsync<T>(Func<string, Task<T>> run)
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("bit-install-").FullName;

        try
        {
            if (TemplateRequirements.FromProject(project).Sdk is { } sdk)
            {
                File.WriteAllText(Path.Combine(folder, "global.json"), sdk.GlobalJson);
            }

            return await run(folder);
        }
        finally
        {
            try
            {
                System.IO.Directory.Delete(folder, recursive: true);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static bool NeedsElevation(string output)
    {
        return output.Contains("Access to the path", StringComparison.OrdinalIgnoreCase)
            || output.Contains("permission denied", StringComparison.OrdinalIgnoreCase)
            || output.Contains("EACCES", StringComparison.Ordinal)
            || output.Contains("Inadequate permissions", StringComparison.OrdinalIgnoreCase)
            || output.Contains("elevat", StringComparison.OrdinalIgnoreCase);
    }

    private static string MajorMinor(string version) => string.Join('.', version.Split('.').Take(2));

    [GeneratedRegex(@"Extension '(?<id>[^']+)' is a built-in extension")]
    private static partial Regex BuiltInExtensionRegex();

    [GeneratedRegex(@"<key>RecommendedXcodeVersion</key>\s*<string>(?<version>[^<]+)</string>")]
    private static partial Regex RecommendedXcodeRegex();

    [GeneratedRegex(@"Xcode\s+(?<version>\d+\.\d+(\.\d+)?)")]
    private static partial Regex XcodeVersionRegex();

    [GeneratedRegex(@"[^A-Za-z0-9._-]+")]
    private static partial Regex GitEmailRegex();

    [GeneratedRegex(@"\b[A-Z0-9]{4}-[A-Z0-9]{4}\b")]
    private static partial Regex OneTimeCodeRegex();

    [GeneratedRegex(@"""dashboardUrl""\s*:\s*""(?<url>[^""]+)""")]
    private static partial Regex DashboardUrlRegex();

    [GeneratedRegex(@"://(\*|\+|0\.0\.0\.0|\[::\])")]
    private static partial Regex WildcardHostRegex();
}
