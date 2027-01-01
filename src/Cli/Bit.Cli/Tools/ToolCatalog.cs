using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Microsoft.Win32;

namespace Bit.Cli.Tools;

public static partial class ToolCatalog
{
    public static IReadOnlyList<Tool> All { get; } =
    [
        new CurlTool(),
        new DotnetSdkTool(),
        new NuGetOrgTool(),
        new GitTool(),
        new GitHubCliTool(),
        new NodeTool(),
        new HomebrewTool(),
        new WslTool(),
        new DockerTool(),
        new AspireCliTool(),
        new DevCertificateTool(),
        new LongPathsTool(),
        new HypervisorPlatformTool(),
        new DeveloperModeTool(),
        new PythonTool(),
        new LinuxAppTool(),
        new XcodeTool(),
        new VsCodeTool(),
        new CloudflaredTool()
    ];

    public static Tool? Find(string id) => All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>What to say about the first name --tools was given that is no tool of bit's; null when there is none.</summary>
    public static string? UnknownIn(IReadOnlyList<string> names) =>
        names.FirstOrDefault(name => Find(name) is null && name.Equals("none", StringComparison.OrdinalIgnoreCase) is false) is { } unknown
            ? $"There's no tool called '{unknown}'. Known tools: {string.Join(", ", All.Select(t => t.Id))}."
            : null;

    /// <summary>Checks the tools that apply to what the context needs, or only the ones <paramref name="only"/> names.</summary>
    public static async Task<IReadOnlyList<ToolCheck>> CheckAsync(ToolContext context, CancellationToken cancellationToken, IReadOnlyCollection<string>? only = null)
    {
        var applicable = All.Where(t => t.AppliesTo(context) && (context.Environment.IsCI is false || t.AppliesInCi(context)) && (only is null || only.Contains(t.Id, StringComparer.OrdinalIgnoreCase))).ToArray();
        var statuses = await Task.WhenAll(applicable.Select(async tool =>
        {
            try
            {
                return await tool.DetectAsync(context, cancellationToken);
            }
            catch (Exception exp) when (exp is not OperationCanceledException)
            {
                return ToolStatus.Missing(exp.Message);
            }
        }));

        var checks = applicable.Select((tool, i) => new ToolCheck(tool, statuses[i], tool.IsNeeded(context), tool.Why(context), statuses[i].IsSatisfied ? null : tool.PlanInstall(context, statuses[i]), tool.ManualInstructions(context, statuses[i])) { Required = tool.IsRequired(context) }).ToList();

        var podmanNeedsWsl = checks.Any(c => c.Tool is DockerTool && (c.Status.State is ToolState.Missing || c.Status.Detail is DockerTool.PodmanWithoutMachine));
        checks.RemoveAll(c => c.Tool is WslTool && podmanNeedsWsl is false);

        var curlNeeded = checks.Any(c => c.Tool is not CurlTool && c.Action is { } action && action.Commands.Any(UsesCurl));
        checks.RemoveAll(c => c.Tool is CurlTool && (c.Status.IsSatisfied || curlNeeded is false));

        if (checks.Any(c => c.Tool is WslTool && c.Status.IsSatisfied is false) && checks.FindIndex(c => c.Tool is DockerTool && c.Action is not null) is var docker and >= 0)
        {
            checks[docker] = checks[docker] with { Action = DockerTool.AfterWslRestart(checks[docker].Action!) };
        }

        var waitForHomebrew = checks.Where(c => context.Environment.IsMacOS && context.PackageManagers.Brew is null && c.Action is null
            && (c.Status.State is ToolState.Missing or ToolState.Outdated) && c.Tool is NodeTool or GitTool or GitHubCliTool or DockerTool or VsCodeTool).ToList();
        checks.RemoveAll(c => c.Tool is HomebrewTool && waitForHomebrew.Count == 0);

        return [.. checks.Select(c => c.Tool is HomebrewTool ? c with { Needed = waitForHomebrew.Any(w => w.Needed), Required = waitForHomebrew.Any(w => w.Required) } : c with { AfterHomebrew = waitForHomebrew.Contains(c) })];
    }

    private static bool UsesCurl(ProcessSpec command) => command.Arguments.Any(argument => argument.Contains("curl -fsSL", StringComparison.Ordinal));

    internal static Version? ParseVersion(string text)
    {
        var match = VersionRegex().Match(text);
        return match.Success && Version.TryParse(match.Value, out var version) ? version : null;
    }

    [GeneratedRegex(@"\d+\.\d+(\.\d+)?")]
    private static partial Regex VersionRegex();

    [GeneratedRegex(@"^(?<manager>\S+) \[(?<controllers>[^\]]*)\]$")]
    private static partial Regex PodmanCgroupsRegex();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_.-]*$")]
    private static partial Regex PodmanMachineNameRegex();

    public static async Task<string?> ResolveSdkAsync(IProcessRunner runner, string directory, CancellationToken cancellationToken)
    {
        var result = await runner.RunAsync(new ProcessSpec { FileName = "dotnet", Arguments = ["--version"], WorkingDirectory = directory, Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);

        return result.Succeeded ? result.OutputLines.Select(l => l.Trim()).LastOrDefault(l => SdkVersionRegex().IsMatch(l)) : null;
    }

    public static async Task<string?> ResolveSdkAsync(IProcessRunner runner, SdkRequirement sdk, CancellationToken cancellationToken)
    {
        var folder = Directory.CreateTempSubdirectory("bit-sdk-").FullName;

        try
        {
            File.WriteAllText(Path.Combine(folder, "global.json"), sdk.GlobalJson);
            return await ResolveSdkAsync(runner, folder, cancellationToken);
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    public static async Task<string?> ContainerRuntimeAsync(IProcessRunner runner, CliEnvironment environment, CancellationToken cancellationToken)
    {
        var docker = await runner.RunAsync(new ProcessSpec { FileName = "docker", Arguments = ["version", "--format", "{{.Server.Version}}"], Timeout = TimeSpan.FromSeconds(20) }, cancellationToken);

        if (docker.Succeeded && ParseVersion(docker.Output) is not null)
            return "docker";

        return DockerTool.FindPodman(runner, environment) is { } podman
            && (await runner.RunAsync(new ProcessSpec { FileName = podman, Arguments = ["container", "ls", "-n", "1"], Timeout = TimeSpan.FromSeconds(20) }, cancellationToken)).Succeeded
            ? "podman"
            : null;
    }

    /// <summary>The command-line tool of the container runtime that answers: docker, or Podman's own; null when neither does.</summary>
    public static async Task<string?> ContainerCliAsync(IProcessRunner runner, CliEnvironment environment, CancellationToken cancellationToken) =>
        await ContainerRuntimeAsync(runner, environment, cancellationToken) switch
        {
            "docker" => "docker",
            "podman" => DockerTool.FindPodman(runner, environment),
            _ => null
        };

    /// <summary>
    /// What this Linux machine lacks of what the Linux app runs on: the libraries it can't start without, then the commands its
    /// secure storage and its links use.
    /// </summary>
    public static async Task<(IReadOnlyList<string> Libraries, IReadOnlyList<string> Commands)> MissingForLinuxAppAsync(IProcessRunner runner, CancellationToken cancellationToken)
    {
        var cache = await runner.RunAsync(new ProcessSpec { FileName = runner.FindExecutable("ldconfig") ?? "/sbin/ldconfig", Arguments = ["-p"], Timeout = TimeSpan.FromSeconds(30) }, cancellationToken);
        var loadable = cache.OutputLines.Select(line => line.Trim().Split(' ', 2)[0]).ToHashSet(StringComparer.Ordinal);

        return (
            [.. LinuxAppLibraries.Where(library => loadable.Contains(library.File) is false).Select(library => library.Name)],
            [.. LinuxAppCommands.Where(command => runner.FindExecutable(command) is null)]);
    }

    private static readonly (string Name, string File)[] LinuxAppLibraries = [("GTK 4", "libgtk-4.so.1"), ("WebKitGTK 6.0", "libwebkitgtk-6.0.so.4")];

    private static readonly string[] LinuxAppCommands = ["secret-tool", "xdg-open"];

    internal const int DockerEngineDidntAnswer = 2;

    private const int DockerEngineWaitSeconds = 180;

    internal static ProcessSpec WaitForDockerEngine(CliEnvironment environment) => environment.IsWindows
        ? new ProcessSpec
        {
            FileName = "powershell.exe",
            Arguments = ["-NoProfile", "-NonInteractive", "-Command", $"$deadline = (Get-Date).AddSeconds({DockerEngineWaitSeconds}); while ((Get-Date) -lt $deadline) {{ docker version --format '{{{{.Server.Version}}}}' *> $null; if ($LASTEXITCODE -eq 0) {{ exit 0 }}; Start-Sleep -Seconds 2 }}; exit {DockerEngineDidntAnswer}"],
            Timeout = TimeSpan.FromSeconds(DockerEngineWaitSeconds + 60)
        }
        : new ProcessSpec
        {
            FileName = "/bin/sh",
            Arguments = ["-c", $"i=0; while [ $i -lt {DockerEngineWaitSeconds / 2} ]; do docker version --format '{{{{.Server.Version}}}}' >/dev/null 2>&1 && exit 0; sleep 2; i=$((i+1)); done; exit {DockerEngineDidntAnswer}"],
            Timeout = TimeSpan.FromSeconds(DockerEngineWaitSeconds + 60)
        };

    public static string? DotnetRoot(ToolContext context) => DotnetRoot(context.Runner);

    public static string? DotnetRoot(IProcessRunner runner)
    {
        var muxer = runner.FindExecutable("dotnet");

        for (var links = 0; muxer is not null && links < 10; links++)
        {
            var separator = muxer.LastIndexOfAny(['/', '\\']);

            if (separator > 0 && Directory.Exists(Path.Combine(muxer[..separator], "host", "fxr")))
                return muxer[..separator];

            try
            {
                muxer = File.ResolveLinkTarget(muxer, returnFinalTarget: false)?.FullName;
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        return null;
    }

    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$")]
    internal static partial Regex SdkVersionRegex();

    private sealed class DotnetSdkTool : Tool
    {
        private const string MacOSRoot = "/usr/local/share/dotnet";

        public override string Id => "dotnet-sdk";

        public override string Name => ".NET SDK";

        public override bool AppliesTo(ToolContext context) => context.Needs.Sdk is not null;

        public override string Why(ToolContext context) => context.Needs.Sdk!.Pinned
            ? $"the project's global.json asks for exactly SDK {context.Needs.Sdk.Version}"
            : $"the project's global.json asks for SDK {context.Needs.Sdk.Version}{(context.Needs.Sdk.RollForward is { } rollForward ? $" with rollForward {rollForward}" : " or a later patch")}";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var sdk = context.Needs.Sdk!;

            if (await ResolveSdkAsync(context.Runner, sdk, cancellationToken) is { } resolved)
                return ToolStatus.Installed(resolved);

            var listed = await context.RunAsync("dotnet", ["--list-sdks"], cancellationToken);
            var installed = listed.OutputLines.Select(l => l.Split(' ')[0]).Where(v => v.Length > 0).ToArray();

            return ToolStatus.Missing($"found {(installed.Length == 0 ? "none" : string.Join(", ", installed))}");
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status)
        {
            var sdk = context.Needs.Sdk!;
            var title = $"Install .NET SDK {sdk.Version}";
            var root = DotnetRoot(context);

            return context.Environment.Os switch
            {
                HostOs.Windows => WindowsAction(context, sdk, root, title),
                HostOs.MacOS when root is MacOSRoot || (root is null && context.Runner.FindExecutable("dotnet") is null) => new ToolAction
                {
                    ToolId = Id,
                    Title = title,
                    Elevation = Elevation.Sudo,
                    Commands = [PackageManagers.Sudo("/bin/sh", "-c", MacPackageScript(context, sdk))]
                },
                _ when root is not null => InstallScriptAction(sdk, root, title),
                _ => null
            };
        }

        public override string? ManualInstructions(ToolContext context) => $"https://dotnet.microsoft.com/download/dotnet/{context.Needs.Sdk?.Channel}";

        private const string TelemetryOptOut = "DOTNET_CLI_TELEMETRY_OPTOUT";

        public override string? Telemetry => "the .NET SDK's telemetry";

        /// <summary>
        /// Its only switch is an environment variable (https://learn.microsoft.com/dotnet/core/tools/telemetry), which covers the user's
        /// other SDKs too and is the .NET SDK's alone: bit's own telemetry doesn't read it. One the user set already stays theirs.
        /// </summary>
        public override async Task<string?> TurnOffTelemetryAsync(ToolContext context, CancellationToken cancellationToken)
        {
            await TurnOffWithVariableAsync(context, TelemetryOptOut, "1", Telemetry!, cancellationToken);

            return null;
        }

        /// <summary>winget puts an SDK in Program Files, where a dotnet in another folder doesn't look.</summary>
        private ToolAction WindowsAction(ToolContext context, SdkRequirement sdk, string? root, string title)
        {
            var elsewhere = root is not null && ProjectProcesses.IsUnder(root, context.Environment.GetVariable("ProgramFiles") ?? @"C:\Program Files") is false;

            return new ToolAction
            {
                ToolId = Id,
                Title = title,
                Elevation = elsewhere && AdministratorNeeds.CanWrite(root!) ? Elevation.None : Elevation.Admin,
                SuccessExitCodes = [0, 3010],
                Commands =
                [
                    new ProcessSpec
                    {
                        FileName = "powershell.exe",
                        Arguments = ["-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", WindowsScript(context, sdk, root, winget: elsewhere is false)],
                        Environment = new Dictionary<string, string?> { ["PSModulePath"] = null },
                        Timeout = TimeSpan.FromMinutes(30)
                    }
                ]
            };
        }

        private static string WindowsScript(ToolContext context, SdkRequirement sdk, string? root, bool winget)
        {
            static string Quote(string value) => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";

            var installDir = root ?? @"C:\Program Files\dotnet";
            var package = winget is false || context.PackageManagers.Winget is null
                ? ""
                : $"winget install --id {(sdk.Preview ? "Microsoft.DotNet.SDK.Preview" : $"Microsoft.DotNet.SDK.{sdk.Version.Split('.')[0]}")} --exact --version {Quote(sdk.Version)} --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity; if (@(0, 3010, -1978335189) -contains $LASTEXITCODE) {{ exit 0 }}; ";

            return $"$ErrorActionPreference = 'Stop'; {package}$installer = Join-Path ([IO.Path]::GetTempPath()) ('dotnet-install-' + [guid]::NewGuid().ToString('N') + '.ps1'); Invoke-WebRequest -UseBasicParsing -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer; & $installer -Version {Quote(sdk.Version)} -InstallDir {Quote(installDir)} -NoPath; exit 0";
        }

        private static string MacPackageScript(ToolContext context, SdkRequirement sdk)
        {
            var arch = context.Environment.Architecture is System.Runtime.InteropServices.Architecture.Arm64 ? "arm64" : "x64";
            var url = $"https://builds.dotnet.microsoft.com/dotnet/Sdk/{sdk.Version}/dotnet-sdk-{sdk.Version}-osx-{arch}.pkg";

            return $"set -e; folder=\"$(mktemp -d)\"; trap 'rm -rf \"$folder\"' EXIT; pkg=\"$folder/dotnet-sdk.pkg\"; curl -fsSL -o \"$pkg\" '{url}'; pkgutil --check-signature \"$pkg\" | grep -q 'Developer ID Installer: Microsoft Corporation'; installer -pkg \"$pkg\" -target /";
        }

        private ToolAction InstallScriptAction(SdkRequirement sdk, string root, string title)
        {
            var script = $"set -e; installer=\"$(mktemp -d)/dotnet-install.sh\"; curl -fsSL -o \"$installer\" https://dot.net/v1/dotnet-install.sh; bash \"$installer\" --version '{sdk.Version}' --install-dir '{root.Replace("'", "'\\''", StringComparison.Ordinal)}' --no-path";
            var userOwned = AdministratorNeeds.CanWrite(root);

            return new ToolAction
            {
                ToolId = Id,
                Title = title,
                Elevation = userOwned ? Elevation.None : Elevation.Sudo,
                Commands = [userOwned ? new ProcessSpec { FileName = "/bin/sh", Arguments = ["-c", script], Timeout = TimeSpan.FromMinutes(30) } : PackageManagers.Sudo("/bin/sh", "-c", script)]
            };
        }
    }

    private sealed class NuGetOrgTool : Tool
    {
        public const string Url = "https://api.nuget.org/v3/index.json";

        public override string Id => "nuget-org";

        public override string Name => "nuget.org package source";

        public override bool AppliesInCi(ToolContext context) => false;

        public override string Why(ToolContext context) => "bit Boilerplate and the project's packages come from nuget.org";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var sources = await context.Runner.RunAsync(new ProcessSpec { FileName = "dotnet", Arguments = ["nuget", "list", "source", "--format", "detailed"], WorkingDirectory = context.Environment.HomeDirectory, Timeout = TimeSpan.FromSeconds(30), Environment = new Dictionary<string, string?> { ["DOTNET_CLI_UI_LANGUAGE"] = "en" } }, cancellationToken);

            if (sources.Succeeded is false)
                return ToolStatus.Installed();

            return FindNuGetOrg(sources.Output) switch
            {
                { Enabled: true } => ToolStatus.Installed(),
                _ when HasAnotherFeed(sources.Output) => ToolStatus.Installed(),
                { } source => new ToolStatus(ToolState.Missing, null, "turned off") { Target = source.Name },
                null => ToolStatus.Missing()
            };
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => new()
        {
            ToolId = Id,
            Title = status.Target is null ? "Add nuget.org as a package source for all your projects" : "Turn on the nuget.org package source for all your projects",
            Commands = [new ProcessSpec { FileName = "dotnet", Arguments = status.Target is { } turnedOff ? ["nuget", "enable", "source", turnedOff] : ["nuget", "add", "source", Url, "--name", "nuget.org"], WorkingDirectory = context.Environment.HomeDirectory }]
        };
    }

    /// <summary>nuget.org among the package sources, the one that is turned on when there are two.</summary>
    public static (string Name, bool Enabled)? FindNuGetOrg(string sources) =>
        NuGetSources(sources).Where(source => IsNuGetOrg(source.Url)).OrderByDescending(source => source.Enabled).Select(source => ((string, bool)?)(source.Name, source.Enabled)).FirstOrDefault();

    /// <summary>Whether packages come from another feed than nuget.org, such as a company's own copy of it.</summary>
    private static bool HasAnotherFeed(string sources) =>
        NuGetSources(sources).Any(source => source.Enabled && IsNuGetOrg(source.Url) is false && source.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase));

    private static bool IsNuGetOrg(string url) => url.Contains("api.nuget.org/v3/index.json", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<(string Name, string Url, bool Enabled)> NuGetSources(string sources)
    {
        var lines = sources.Split('\n').Select(l => l.Trim()).ToList();

        for (var i = 0; i < lines.Count - 1; i++)
        {
            if (NuGetSourceRegex().Match(lines[i]) is { Success: true } source)
                yield return (source.Groups["name"].Value, lines[i + 1], source.Groups["state"].Value is "Enabled");
        }
    }

    [GeneratedRegex(@"^\d+\.\s+(?<name>.+?)\s+\[(?<state>Enabled|Disabled)\]$")]
    private static partial Regex NuGetSourceRegex();

    private sealed class CurlTool : Tool
    {
        public override string Id => "curl";

        public override string Name => "curl";

        public override bool AppliesTo(ToolContext context) => context.Environment.IsLinux;

        public override string Why(ToolContext context) => "downloads the other tools' installers";

        public override bool IsNeeded(ToolContext context) => true;

        public override Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken) =>
            Task.FromResult(context.Runner.FindExecutable("curl") is null ? ToolStatus.Missing() : ToolStatus.Installed());

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => context.PackageManagers.LinuxInstall(Id, "Install curl", "curl", "curl", "curl");
    }

    private sealed class GitTool : Tool
    {
        public override string Id => "git";

        public override string Name => "Git";

        public override string Why(ToolContext context) => context.Needs.ClonesProject ? "clones the project" : "version control";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var result = await context.RunAsync("git", ["--version"], cancellationToken);
            return result.Succeeded ? ToolStatus.Installed(ParseVersion(result.Output)?.ToString()) : ToolStatus.Missing();
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => context.Environment.Os switch
        {
            HostOs.Windows => context.PackageManagers.WingetInstall(Id, "Install Git", "Git.Git"),
            HostOs.MacOS => context.PackageManagers.BrewInstall(Id, "Install Git", "git"),
            _ => context.PackageManagers.LinuxInstall(Id, "Install Git", "git", "git", "git")
        };

        public override string? ManualInstructions(ToolContext context) => "https://git-scm.com/downloads";
    }

    private sealed class GitHubCliTool : Tool
    {
        public override string Id => "gh";

        public override string Name => "GitHub CLI";

        public override bool AppliesTo(ToolContext context) => context.Needs.GitHubRepo || context.Needs.CloneFromGitHub || context.Needs.Codespaces;

        public override string Why(ToolContext context) => context.Needs switch
        {
            { GitHubRepo: true } => "creates the project's private GitHub repository and pushes main to it",
            { Codespaces: true } => "creates, starts and connects to the project's GitHub codespace",
            _ => "signs in to GitHub, so a private repository can be cloned"
        };

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var result = await context.RunAsync("gh", ["--version"], cancellationToken);
            return result.Succeeded ? ToolStatus.Installed(ParseVersion(result.Output)?.ToString()) : ToolStatus.Missing();
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => context.Environment.Os switch
        {
            HostOs.Windows => context.PackageManagers.WingetInstall(Id, "Install the GitHub CLI", "GitHub.cli"),
            HostOs.MacOS => context.PackageManagers.BrewInstall(Id, "Install the GitHub CLI", "gh"),
            _ => context.PackageManagers.LinuxInstall(Id, "Install the GitHub CLI", "gh", "gh", "github-cli")
        };

        public override string? ManualInstructions(ToolContext context) => "https://cli.github.com";

        public override string? Telemetry => "the GitHub CLI's telemetry";

        // https://cli.github.com/manual/gh_config
        public override Task<string?> TurnOffTelemetryAsync(ToolContext context, CancellationToken cancellationToken)
            => TurnOffWithAsync(context, "gh", ["config", "set", "telemetry", "disabled"], cancellationToken);
    }

    private static async Task<string?> TurnOffWithAsync(ToolContext context, string fileName, string[] arguments, CancellationToken cancellationToken)
    {
        var result = await context.RunAsync(fileName, arguments, cancellationToken, TimeSpan.FromMinutes(1));

        return result.Succeeded
            ? null
            : throw new InvalidOperationException($"{Path.GetFileNameWithoutExtension(fileName)} {string.Join(' ', arguments)}: {result.OutputLines.LastOrDefault(l => l.Trim().Length > 0) ?? $"exit code {result.ExitCode}"}");
    }

    private sealed class NodeTool : Tool
    {
        public const int MinimumMajor = 20;

        public override string Id => "node";

        public override string Name => "Node.js";

        public override string Why(ToolContext context) => "the build runs npm, TypeScript and Sass to produce the app's CSS and JS";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var result = await context.RunAsync("node", ["--version"], cancellationToken);

            if (result.Succeeded is false)
                return ToolStatus.Missing();

            var version = ParseVersion(result.Output);
            var minimum = context.Needs.NodeMajor ?? MinimumMajor;

            return version is null || version.Major < minimum
                ? new ToolStatus(ToolState.Outdated, version?.ToString(), $"{minimum} or later is needed")
                : ToolStatus.Installed(version.ToString());
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status)
        {
            var title = status.State is ToolState.Outdated ? "Update Node.js to the LTS version" : "Install Node.js LTS";
            var manager = FindNodeVersionManager(context.Environment, context.Runner);

            if (manager is not NodeVersionManager.None)
                return VersionManagerInstall(context, manager, $"{title} with {VersionManagerName(manager)}, as the default for all your projects");

            if (context.Environment.IsWindows)
                return context.PackageManagers.WingetInstall(Id, title, "OpenJS.NodeJS.LTS");

            if (context.Environment.IsMacOS)
                return context.PackageManagers.BrewInstall(Id, title, "node");

            if (context.PackageManagers.Apt is not null)
            {
                return new ToolAction
                {
                    ToolId = Id,
                    Title = title,
                    Elevation = Elevation.Sudo,
                    Commands =
                    [
                        PackageManagers.Sudo("bash", "-c", "set -o pipefail; curl -fsSL https://deb.nodesource.com/setup_lts.x | bash -"),
                        PackageManagers.Sudo("apt-get", [.. PackageManagers.AptInstall, "nodejs"])
                    ],
                    InstalledExecutables = PackageExecutables
                };
            }

            return context.PackageManagers.LinuxInstall(Id, title, "nodejs npm", "nodejs npm", "nodejs npm") is { } install
                ? install with { InstalledExecutables = PackageExecutables }
                : null;
        }

        private static readonly string[] PackageExecutables = ["/usr/bin/node", "/usr/bin/npm", "/usr/bin/npx"];

        public override string? ManualInstructions(ToolContext context) => "https://nodejs.org/en/download";

        private static string VersionManagerName(NodeVersionManager manager) => manager switch
        {
            NodeVersionManager.Volta => "Volta",
            NodeVersionManager.Fnm => "fnm",
            _ => "nvm"
        };

        private ToolAction VersionManagerInstall(ToolContext context, NodeVersionManager manager, string title)
        {
            static ProcessSpec Run(string fileName, params string[] arguments) => new() { FileName = fileName, Arguments = arguments, Timeout = TimeSpan.FromMinutes(15) };

            return manager switch
            {
                NodeVersionManager.Volta => new ToolAction { ToolId = Id, Title = title, Commands = [Run("volta", "install", "node@lts")] },
                NodeVersionManager.Fnm => new ToolAction
                {
                    ToolId = Id,
                    Title = title,
                    Commands = [Run("fnm", "install", "--lts"), Run("fnm", "default", "lts-latest")],
                    PathProbe = Run("fnm", "exec", "--using=lts-latest", "--", "node", "-p", "require('path').dirname(process.execPath)")
                },
                NodeVersionManager.NvmWindows => new ToolAction { ToolId = Id, Title = title, Elevation = Elevation.Admin, Commands = [Run("nvm", "install", "lts"), Run("nvm", "use", "lts")] },
                _ => new ToolAction
                {
                    ToolId = Id,
                    Title = title,
                    Commands = [Run("bash", "-c", $"{LoadNvm(context.Environment)}; nvm install --lts && nvm alias default 'lts/*'")],
                    PathProbe = Run("bash", "-c", $"{LoadNvm(context.Environment)}; dirname \"$(nvm which default)\"")
                }
            };
        }

        private static string LoadNvm(CliEnvironment environment)
        {
            return $". '{NvmDirectory(environment).Replace("'", "'\\''", StringComparison.Ordinal)}/nvm.sh' >/dev/null 2>&1";
        }
    }

    private static string NvmDirectory(CliEnvironment environment) => environment.GetVariable("NVM_DIR") ?? Path.Combine(environment.HomeDirectory, ".nvm");

    public enum NodeVersionManager
    {
        None,
        Volta,
        Fnm,
        NvmWindows,
        Nvm
    }

    public static NodeVersionManager FindNodeVersionManager(CliEnvironment environment, IProcessRunner runner)
    {
        static bool Under(string path, string? directory) => directory is not null && path.StartsWith(directory.Replace('\\', '/').TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase);

        if (runner.FindExecutable("node")?.Replace('\\', '/') is { } node)
        {
            if (node.Contains("/.volta/", StringComparison.OrdinalIgnoreCase) || node.Contains("/Volta/", StringComparison.OrdinalIgnoreCase))
                return NodeVersionManager.Volta;

            if (node.Contains("/fnm_multishells/", StringComparison.OrdinalIgnoreCase) || node.Contains("/fnm/node-versions/", StringComparison.OrdinalIgnoreCase))
                return NodeVersionManager.Fnm;

            if (environment.IsWindows)
                return environment.GetVariable("NVM_HOME") is { } nvmHome && (Under(node, environment.GetVariable("NVM_SYMLINK")) || Under(node, nvmHome)) ? NodeVersionManager.NvmWindows : NodeVersionManager.None;

            return node.Contains("/.nvm/versions/node/", StringComparison.Ordinal) || Under(node, Path.Combine(NvmDirectory(environment), "versions", "node")) ? NodeVersionManager.Nvm : NodeVersionManager.None;
        }

        if (runner.FindExecutable("volta") is not null)
            return NodeVersionManager.Volta;

        if (runner.FindExecutable("fnm") is not null)
            return NodeVersionManager.Fnm;

        if (environment.IsWindows)
            return environment.GetVariable("NVM_HOME") is not null && runner.FindExecutable("nvm") is not null ? NodeVersionManager.NvmWindows : NodeVersionManager.None;

        return File.Exists(Path.Combine(NvmDirectory(environment), "nvm.sh")) ? NodeVersionManager.Nvm : NodeVersionManager.None;
    }

    private sealed class HomebrewTool : Tool
    {
        public override string Id => "homebrew";

        public override string Name => "Homebrew";

        public override bool AppliesTo(ToolContext context) => context.Environment.IsMacOS;

        public override string Why(ToolContext context) => "installs the other tools on macOS";

        public override bool IsNeeded(ToolContext context) => true;

        public override Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(context.PackageManagers.Brew is null ? ToolStatus.Missing() : ToolStatus.Installed());
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => new()
        {
            ToolId = Id,
            Title = "Install Homebrew",
            Interactive = true,
            PromptNotice = "Homebrew's installer will ask for your Mac's password and for Return",
            Commands = [new ProcessSpec { FileName = "/bin/bash", Arguments = ["-c", "script=\"$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)\" && /bin/bash -c \"$script\""], Interactive = true }]
        };

        public override string? ManualInstructions(ToolContext context) => "https://brew.sh";

        public override string? Telemetry => "Homebrew's analytics";

        // https://docs.brew.sh/Analytics: its installer sends none, so turning them off before the tools that come with it is in time
        public override Task<string?> TurnOffTelemetryAsync(ToolContext context, CancellationToken cancellationToken)
            => TurnOffWithAsync(context, context.PackageManagers.Brew ?? "brew", ["analytics", "off"], cancellationToken);
    }

    private static async Task<bool> WindowsFeatureEnabledAsync(ToolContext context, string feature, CancellationToken cancellationToken)
    {
        var result = await context.RunAsync("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", $"(Get-CimInstance Win32_OptionalFeature -Filter \"Name='{feature}'\").InstallState"], cancellationToken);
        return result.Succeeded && result.Output.Trim() == "1";
    }

    private static ProcessSpec EnableFeatureCommand(string feature) => new() { FileName = "dism.exe", Arguments = ["/online", "/enable-feature", $"/featurename:{feature}", "/all", "/norestart"], Timeout = TimeSpan.FromMinutes(30) };

    private static ToolAction EnableWindowsFeature(string toolId, string name, string feature) => new()
    {
        ToolId = toolId,
        Title = $"Turn on the {name}",
        Elevation = Elevation.Admin,
        AfterInstall = $"Restart Windows to finish turning on the {name}.",
        SuccessExitCodes = [0, 3010],
        Commands = [EnableFeatureCommand(feature)]
    };

    private sealed class WslTool : Tool
    {
        public override string Id => "wsl";

        public override string Name => "WSL";

        public override bool AppliesInCi(ToolContext context) => false;

        public override bool AppliesTo(ToolContext context) => context.Environment.IsWindows && context.Needs.Aspire;

        public override string Why(ToolContext context) => "Podman runs its containers in WSL 2";

        public override bool IsNeeded(ToolContext context) => context.Needs.Aspire;

        public override bool IsRequired(ToolContext context) => context.Needs.ContainersRequired;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var result = await context.RunAsync("wsl.exe", ["--status"], cancellationToken, environment: new Dictionary<string, string?> { ["WSL_UTF8"] = "1" });
            return result.Succeeded ? ToolStatus.Installed() : ToolStatus.Missing();
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status)
        {
            var action = context.PackageManagers.WingetInstall(Id, "Install WSL", "Microsoft.WSL", afterInstall: "Restart Windows to finish installing WSL.") is { } winget
                ? winget with { Commands = [EnableFeatureCommand("VirtualMachinePlatform"), .. winget.Commands] }
                : new()
                {
                    ToolId = Id,
                    Title = "Install WSL",
                    Elevation = Elevation.Admin,
                    AfterInstall = "Restart Windows to finish installing WSL.",
                    SuccessExitCodes = [0, 3010],
                    Commands = [new ProcessSpec { FileName = "wsl.exe", Arguments = ["--install", "--no-distribution"], Timeout = TimeSpan.FromMinutes(30) }]
                };

            return action with { Optional = context.Needs.ContainersRequired is false };
        }

        public override string? ManualInstructions(ToolContext context) => "https://learn.microsoft.com/windows/wsl/install";
    }

    private sealed class DockerTool : Tool
    {
        internal const string PodmanWithoutMachine = "Podman has no machine yet";

        private const string PodmanMachineStopped = "Podman's machine isn't running";

        private const string PodmanWithoutMemoryLimits = "Podman's machine gives containers no memory limits, which the database needs";

        private const string LegacySystemdFolder = "/root/podman-legacy-systemd";

        private static readonly Version PodmanWithWslSystemd = new(6, 2);

        private const string DockerWithoutAccess = "your user can't reach it";

        private const string SignOutAndIn = "Sign out and back in so your user can run docker without sudo.";

        private static readonly string[] DockerScriptDistributions = ["centos", "fedora", "rhel", "rocky"];

        public override string Id => "docker";

        public override string Name => "Docker or Podman";

        public override bool AppliesInCi(ToolContext context) => false;

        public override string Why(ToolContext context) => context.Needs switch
        {
            { Aspire: false } => "runs containers; this project doesn't need it without Aspire",
            { ContainersRequired: true, Containers.Count: > 0 } needs => $"Aspire runs {Join(needs.Containers)} in containers",
            { Containers.Count: > 0 } needs => $"Aspire runs {Join(needs.Containers)} in containers; the app also runs without them",
            { ContainersRequired: true } => "Aspire runs the project's database or other resources in containers",
            _ => "Aspire runs resources such as Mailpit in containers; the app also runs without them"
        };

        private static string Join(IReadOnlyList<string> items) => items.Count == 1 ? items[0] : $"{string.Join(", ", items.SkipLast(1))} and {items[^1]}";

        public override bool IsNeeded(ToolContext context) => context.Needs.Aspire;

        public override bool IsRequired(ToolContext context) => context.Needs.ContainersRequired;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var server = await context.RunAsync("docker", ["version", "--format", "{{.Server.Version}}"], cancellationToken, TimeSpan.FromSeconds(20));

            if (server.Succeeded && ParseVersion(server.Output) is { } version)
                return ToolStatus.Installed(version.ToString());

            if (FindPodman(context) is { } podman)
            {
                if ((await context.RunAsync(podman, ["container", "ls", "-n", "1"], cancellationToken, TimeSpan.FromSeconds(20))).Succeeded)
                {
                    var podmanVersion = $"Podman {ParseVersion((await context.RunAsync(podman, ["--version"], cancellationToken)).Output)}".Trim();

                    return context.Environment.IsWindows && await CheckMemoryLimitsAsync(context, podman, cancellationToken) is (false, var machine)
                        ? new ToolStatus(ToolState.NeedsRepair, podmanVersion, PodmanWithoutMemoryLimits) { Target = machine }
                        : ToolStatus.Installed(podmanVersion);
                }

                if (context.Environment.IsWindows || (context.Environment.IsMacOS && context.Runner.FindExecutable("docker") is null))
                    return new ToolStatus(ToolState.NotRunning, null, (await context.RunAsync(podman, ["machine", "inspect"], cancellationToken)).Succeeded ? PodmanMachineStopped : PodmanWithoutMachine);
            }

            if (context.Environment.IsLinux && server.Output.Contains("permission denied", StringComparison.OrdinalIgnoreCase))
                return new ToolStatus(ToolState.NotRunning, null, DockerWithoutAccess);

            var client = await context.RunAsync("docker", ["--version"], cancellationToken);
            return client.Succeeded ? new ToolStatus(ToolState.NotRunning, ParseVersion(client.Output)?.ToString(), "installed, but not running") : ToolStatus.Missing();
        }

        /// <summary>
        /// WSL 3 changed cgroups: a machine Podman 6.1 or older created runs systemd in a namespace of its own, which can't give containers
        /// the memory controller, so a container with a memory setting, such as the AppHost's PostgreSQL, doesn't start
        /// (podman issues #29749 and #29966). The machine's name comes back only when bit knows the repair: the machine is that older kind,
        /// or Podman manages its cgroups without systemd.
        /// </summary>
        private static async Task<(bool MemoryLimits, string? Machine)> CheckMemoryLimitsAsync(ToolContext context, string podman, CancellationToken cancellationToken)
        {
            var info = await context.RunAsync(podman, ["info", "--format", "{{.Host.CgroupManager}} {{.Host.CgroupControllers}}"], cancellationToken, TimeSpan.FromSeconds(20));

            if (info.Succeeded is false || info.OutputLines.Select(line => PodmanCgroupsRegex().Match(line.Trim())).LastOrDefault(match => match.Success) is not { } cgroups
                || cgroups.Groups["controllers"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("memory"))
                return (true, null);

            var inspect = await context.RunAsync(podman, ["machine", "inspect", "--format", "{{.Name}}"], cancellationToken);

            if (inspect.Succeeded is false || inspect.OutputLines.Select(line => line.Trim()).LastOrDefault(PodmanMachineNameRegex().IsMatch) is not { } machine)
                return (false, null);

            var olderKind = cgroups.Groups["manager"].Value is "cgroupfs"
                || (await context.RunAsync("wsl.exe", ["-d", WslDistribution(machine), "--exec", "test", "-e", "/usr/local/bin/enterns"], cancellationToken)).Succeeded;

            return (false, olderKind ? machine : null);
        }

        /// <summary>Podman names a machine's WSL distribution after it, with podman- in front unless the name starts with podman.</summary>
        private static string WslDistribution(string machine) => machine.StartsWith("podman", StringComparison.Ordinal) ? machine : "podman-" + machine;

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status)
        {
            return Plan(context, status) is { } action ? action with { Optional = context.Needs.ContainersRequired is false } : null;
        }

        private ToolAction? Plan(ToolContext context, ToolStatus status)
        {
            if (status.State is ToolState.NeedsRepair)
                return status.Target is { } machine && FindPodman(context) is { } podman ? MoveToWslSystemd(context, status, podman, machine) : null;

            if (status.State is ToolState.NotRunning)
            {
                return context.Environment.Os switch
                {
                    _ when status.Detail is PodmanWithoutMachine or PodmanMachineStopped && FindPodman(context) is { } podman
                        => new ToolAction { ToolId = Id, Title = status.Detail is PodmanWithoutMachine ? PodmanTitle(context, "Start Podman") : "Start Podman", Commands = PodmanMachine(context, podman, init: status.Detail is PodmanWithoutMachine) },
                    HostOs.Windows when FindDockerDesktop(context) is { } desktop
                        => StartDockerDesktop(context, new ProcessSpec { FileName = "powershell.exe", Arguments = ["-NoProfile", "-NonInteractive", "-Command", $"Start-Process -FilePath '{desktop.Replace("'", "''", StringComparison.Ordinal)}'"] }),
                    HostOs.MacOS when context.Runner.FindExecutable("colima") is { } colima
                        => new ToolAction { ToolId = Id, Title = "Start Colima", Commands = [new ProcessSpec { FileName = colima, Arguments = ["start"], Timeout = TimeSpan.FromMinutes(15) }] },
                    HostOs.MacOS when Directory.Exists("/Applications/Docker.app")
                        => StartDockerDesktop(context, new ProcessSpec { FileName = "open", Arguments = ["-a", "Docker"] }),
                    HostOs.Linux when status.Detail is DockerWithoutAccess
                        => new ToolAction { ToolId = Id, Title = "Enable Docker for your user", Elevation = Elevation.Sudo, AfterInstall = SignOutAndIn, Commands = [JoinDockerGroup(context)] },
                    HostOs.Linux => new ToolAction { ToolId = Id, Title = "Start Docker", Elevation = Elevation.Sudo, Commands = [PackageManagers.Sudo("systemctl", "start", "docker")] },
                    _ => null
                };
            }

            return context.Environment.Os switch
            {
                HostOs.Windows => context.PackageManagers.WingetInstall(Id, PodmanTitle(context, "Install Podman"), "Podman.CLI", admin: false) is { } winget
                    ? winget with { Commands = [.. winget.Commands, .. PodmanMachine(context, PodmanInstallPath(context), init: true)] }
                    : null,
                HostOs.MacOS => Colima(context),
                _ when context.PackageManagers is { Apt: null, Dnf: not null, Distribution: { } distribution } && DockerScriptDistributions.Contains(distribution) is false => null,
                _ when context.PackageManagers.Apt is not null || context.PackageManagers.Dnf is not null => new ToolAction
                {
                    ToolId = Id,
                    Title = "Install Docker Engine",
                    Elevation = Elevation.Sudo,
                    AfterInstall = SignOutAndIn,
                    Commands =
                    [
                        PackageManagers.Sudo("bash", "-c", "set -o pipefail; curl -fsSL https://get.docker.com | sh"),
                        JoinDockerGroup(context),
                        PackageManagers.Sudo("systemctl", "enable", "--now", "docker")
                    ]
                },
                _ => context.PackageManagers.LinuxInstall(Id, "Install Docker", "docker.io docker-buildx", "docker docker-buildx", "docker docker-buildx", SignOutAndIn) is { } install
                    ? install with { Commands = [.. install.Commands, JoinDockerGroup(context), PackageManagers.Sudo("systemctl", "enable", "--now", "docker")] }
                    : null
            };
        }

        public override string? ManualInstructions(ToolContext context) => context.Environment.Os switch
        {
            HostOs.Windows => "https://podman.io/docs/installation#windows",
            HostOs.MacOS => "https://github.com/abiosoft/colima#installation",
            _ => "https://docs.docker.com/engine/install/"
        };

        public override string? ManualInstructions(ToolContext context, ToolStatus status) => status.State switch
        {
            ToolState.NotRunning => "start Docker Desktop, or whatever runs the engine of your docker command",
            ToolState.NeedsRepair => "https://github.com/podman-container-tools/podman/issues/29749",
            _ => ManualInstructions(context)
        };

        /// <summary>
        /// Moves a machine Podman 6.1 or older created onto WSL's own systemd in place, the way Podman 6.2 creates one (podman PRs #29837 and
        /// #30130), so its volumes stay; a new machine would start without them. Podman in the machine is updated first, and the setting that
        /// overrides the image's cgroupfs is written while the machine runs, when its /etc/containers is the one Podman reads. With the machine
        /// stopped, the files the older kind starts systemd with move to /root/podman-legacy-systemd, and WSL's systemd and Podman 6.2's
        /// bootstrap take their place. A Podman older than 6.2 doesn't know such a machine, so it's updated with winget first.
        /// </summary>
        private ToolAction? MoveToWslSystemd(ToolContext context, ToolStatus status, string podman, string machine)
        {
            var distribution = WslDistribution(machine);

            ProcessSpec Podman(params string[] arguments) => new() { FileName = podman, Arguments = arguments, Timeout = TimeSpan.FromMinutes(15) };

            ProcessSpec Wsl(params string[] arguments) => new() { FileName = "wsl.exe", Arguments = arguments, Environment = new Dictionary<string, string?> { ["WSL_UTF8"] = "1" }, Timeout = TimeSpan.FromMinutes(5) };

            IReadOnlyList<ProcessSpec> commands =
            [
                Podman("machine", "ssh", machine, "sudo -n dnf -y -q upgrade podman crun containers-common"),
                Podman("machine", "ssh", machine, SystemdCgroupsScript),
                Podman("machine", "stop", machine),
                Wsl("-d", distribution, "-u", "root", "--exec", "sh", "-c", WslSystemdScript),
                Wsl("--terminate", distribution),
                Podman("machine", "start", machine)
            ];

            var note = $"its old setup files are in {LegacySystemdFolder}";

            if (ParseVersion(status.Version ?? "") is not { } version || version >= PodmanWithWslSystemd)
                return new ToolAction { ToolId = Id, Title = "Move Podman's machine to WSL's systemd, which restarts it and keeps its volumes", Note = note, Commands = commands };

            return context.PackageManagers.WingetInstall(Id, "Update Podman to move its machine to WSL's systemd, which restarts it and keeps its volumes", "Podman.CLI", admin: false) is { } update
                ? update with { Note = note, Commands = [.. update.Commands, PodmanAtLeast(podman, PodmanWithWslSystemd), .. commands] }
                : null;
        }

        private const string SystemdCgroupsScript = "sudo -n mkdir -p /etc/containers/containers.conf.d"
            + " && printf '# bit: on WSL 3, containers get memory limits only through systemd\\n[engine]\\ncgroup_manager = \\042systemd\\042\\n'"
            + " | sudo -n tee /etc/containers/containers.conf.d/999-wsl3-systemd-cgroups.conf >/dev/null";

        private static readonly string WslSystemdScript = string.Join("; ",
            "set -e",
            $"keep={LegacySystemdFolder}",
            "mkdir -p $keep",
            "for f in /etc/wsl.conf /root/bootstrap; do if [ -f $f ] && [ ! -e $keep/${f##*/} ]; then cp -p $f $keep/; fi; done",
            "for f in /usr/local/bin/enterns /etc/profile.d/enterns.sh; do if [ -e $f ]; then mv -f $f $keep/; fi; done",
            "touch /etc/wsl.conf",
            "{ printf '[boot]\\nsystemd=true\\n\\n'; awk '/^[[:space:]]*\\[/ { skip = $0 ~ /^[[:space:]]*\\[boot\\][[:space:]]*$/ } !skip' /etc/wsl.conf; } > /etc/wsl.conf.bit",
            "grep -q '^[[:space:]]*\\[user\\]' /etc/wsl.conf.bit || printf '\\n[user]\\ndefault=user\\n' >> /etc/wsl.conf.bit",
            "mv -f /etc/wsl.conf.bit /etc/wsl.conf",
            "printf '#!/bin/bash\\ntimeout 60 systemctl is-system-running --wait >/dev/null 2>&1 || true\\nnohup sleep infinity </dev/null >/dev/null 2>&1 &\\nsleep 0.1\\n' > /root/bootstrap",
            "chmod 755 /root/bootstrap");

        private static ProcessSpec PodmanAtLeast(string podman, Version minimum) => new()
        {
            FileName = "powershell.exe",
            Arguments = ["-NoProfile", "-NonInteractive", "-Command", $"$found = & '{podman.Replace("'", "''", StringComparison.Ordinal)}' --version | Out-String; if ($found -match '(\\d+\\.\\d+)' -and [version]$Matches[1] -ge [version]'{minimum.Major}.{minimum.Minor}') {{ exit 0 }}; Write-Output 'Podman is still older than {minimum.Major}.{minimum.Minor} after the update.'; exit 1"],
            Timeout = TimeSpan.FromMinutes(1)
        };

        private ToolAction StartDockerDesktop(ToolContext context, ProcessSpec start) => new()
        {
            ToolId = Id,
            Title = "Start Docker Desktop",
            Commands = [start, WaitForDockerEngine(context.Environment)],
            Partial = new PartialSuccess(DockerEngineDidntAnswer, $"it didn't answer within {DockerEngineWaitSeconds / 60} minutes", "Docker Desktop may be waiting for you to accept its terms or sign in. Aspire needs it running.", StepStatus.Warning)
        };

        private static ProcessSpec JoinDockerGroup(ToolContext context) => PackageManagers.Sudo("usermod", "-aG", "docker", context.Environment.GetVariable("USER") ?? Environment.UserName);

        private static string PodmanTitle(ToolContext context, string title) => context.Environment.IsWindows ? $"{title}, which also starts when you sign in" : title;

        private static IReadOnlyList<ProcessSpec> PodmanMachine(ToolContext context, string podman, bool init)
        {
            var start = new ProcessSpec { FileName = podman, Arguments = init ? ["machine", "init", "--now"] : ["machine", "start"], Timeout = TimeSpan.FromMinutes(30) };

            if (init is false || context.Environment.IsWindows is false)
                return [start];

            // Windows runs an entry of at most 260 characters
            var atSignIn = $"powershell.exe -NoProfile -WindowStyle Hidden -Command \"$p='{podman.Replace("'", "''", StringComparison.Ordinal)}'; & $p machine inspect *>$null; if ($LASTEXITCODE) {{& $p machine init --now}} else {{& $p machine start}}\"";

            return [new ProcessSpec { FileName = "reg.exe", Arguments = ["add", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", "/v", "Podman", "/t", "REG_SZ", "/d", atSignIn, "/f"] }, start];
        }

        public static ToolAction AfterWslRestart(ToolAction action) => action with
        {
            Commands = [.. action.Commands.Where(command => command.Arguments.FirstOrDefault() is not "machine")],
            AfterInstall = "Podman sets up its machine when you next sign in, after the restart WSL needs."
        };

        private static ToolAction? Colima(ToolContext context)
        {
            if (context.PackageManagers.Brew is not { } brew)
                return null;

            return new ToolAction
            {
                ToolId = "docker",
                Title = "Install Colima and Docker",
                Partial = new PartialSuccess(DockerEngineDidntAnswer, $"it didn't answer within {DockerEngineWaitSeconds / 60} minutes", "Aspire needs it running; colima start starts it.", StepStatus.Warning),
                Commands =
                [
                    new ProcessSpec { FileName = brew, Arguments = ["install", "colima", "docker", "docker-buildx"], Timeout = TimeSpan.FromMinutes(30) },
                    new ProcessSpec { FileName = "/bin/sh", Arguments = ["-c", "mkdir -p \"$HOME/.docker/cli-plugins\" && { [ -e \"$HOME/.docker/cli-plugins/docker-buildx\" ] || ln -sfn \"$(\"$0\" --prefix)/opt/docker-buildx/bin/docker-buildx\" \"$HOME/.docker/cli-plugins/docker-buildx\"; }", brew] },
                    new ProcessSpec { FileName = "/bin/sh", Arguments = ["-c", "colima=\"$(dirname \"$0\")/colima\" && \"$colima\" start --cpu 4 --memory 6 --mount \"$HOME:w\" --mount /var/folders:w && \"$colima\" stop && \"$0\" services start colima", brew], Timeout = TimeSpan.FromMinutes(30) },
                    WaitForDockerEngine(context.Environment)
                ]
            };
        }

        private static string? FindPodman(ToolContext context) => FindPodman(context.Runner, context.Environment);

        internal static string? FindPodman(IProcessRunner runner, CliEnvironment environment)
        {
            if (runner.FindExecutable("podman") is { } podman)
                return podman;

            var installed = PodmanInstallPath(environment);
            return environment.IsWindows && File.Exists(installed) ? installed : null;
        }

        private static string PodmanInstallPath(ToolContext context) => PodmanInstallPath(context.Environment);

        private static string PodmanInstallPath(CliEnvironment environment)
            => Path.Combine(environment.GetVariable("LOCALAPPDATA") ?? Path.Combine(environment.HomeDirectory, "AppData", "Local"), "Programs", "Podman", "podman.exe");

        /// <summary>
        /// Docker Desktop's launcher, at the root of the installation whose resources\bin has the docker on PATH, then where
        /// Windows says it is installed, then in Program Files. The folders above docker.exe are tried from the root down:
        /// resources has a command-line tool named Docker desktop.exe (Docker Desktop 4.103), which Windows' file names, blind
        /// to case, would take for the launcher, and which starts nothing (bitfabric#825).
        /// </summary>
        private static string? FindDockerDesktop(ToolContext context)
        {
            var folders = new List<string?>();

            for (var folder = Path.GetDirectoryName(context.Runner.FindExecutable("docker")); folder is not null && folders.Count < 3; folder = Path.GetDirectoryName(folder))
            {
                folders.Insert(0, folder);
            }

            folders.Add(OperatingSystem.IsWindows() ? RegisteredDockerDesktop() : null);
            folders.Add(Path.Combine(context.Environment.GetVariable("ProgramFiles") ?? @"C:\Program Files", "Docker", "Docker"));

            return folders.OfType<string>().Select(folder => Path.Combine(folder, "Docker Desktop.exe")).FirstOrDefault(File.Exists);
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static string? RegisteredDockerDesktop()
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Docker Desktop");
            return (key?.GetValue("InstallLocation") as string) is { Length: > 0 } location ? location : null;
        }
    }

    private sealed class AspireCliTool : Tool
    {
        public override string Id => "aspire";

        public override string Name => "Aspire CLI";

        public override bool AppliesInCi(ToolContext context) => false;

        public override bool AppliesTo(ToolContext context) => context.Needs.Aspire;

        public override string Why(ToolContext context) => "runs the project with aspire start, and backs the aspire MCP server";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var result = await context.RunAsync("aspire", ["--version"], cancellationToken);

            if (result.Succeeded is false)
                return ToolStatus.Missing();

            var version = ParseVersion(result.Output);

            return context.Needs.AspireVersion is { } wanted && (version is null || Normalize(version) < Normalize(wanted))
                ? new ToolStatus(ToolState.Outdated, version?.ToString(), $"the AppHost uses Aspire {wanted}")
                : ToolStatus.Installed(version?.ToString());
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status)
        {
            var wanted = context.Needs.AspireVersion?.ToString();
            var outdated = status.State is ToolState.Outdated;
            string[] version = wanted is null ? [] : ["--version", wanted];
            var aspire = outdated ? context.Runner.FindExecutable("aspire") : null;
            var dotnetTools = Path.Combine(context.Environment.HomeDirectory, ".dotnet", "tools");
            var dotnetTool = new ProcessSpec { FileName = "dotnet", Arguments = ["tool", outdated ? "update" : "install", "--global", "Aspire.Cli", .. version], Timeout = TimeSpan.FromMinutes(10) };

            return new ToolAction
            {
                ToolId = Id,
                Title = outdated ? $"Update the Aspire CLI to {wanted}" : wanted is null ? "Install the Aspire CLI" : $"Install the Aspire CLI {wanted}",
                Commands = [outdated is false ? NativeInstaller(context, wanted)
                    : aspire is not null && string.Equals(Path.GetDirectoryName(aspire), dotnetTools, StringComparison.OrdinalIgnoreCase) is false
                    ? new ProcessSpec { FileName = aspire, Arguments = ["update", "--self", "--channel", "stable"], Timeout = TimeSpan.FromMinutes(10) }
                    : dotnetTool],
                Fallback = outdated ? [] : [dotnetTool]
            };
        }

        private static ProcessSpec NativeInstaller(ToolContext context, string? version)
        {
            var installPath = Path.Combine(context.Environment.HomeDirectory, ".aspire", "bin");

            if (context.Environment.IsWindows)
            {
                var script = "$installer = Join-Path ([IO.Path]::GetTempPath()) ('aspire-install-' + [guid]::NewGuid().ToString('N') + '.ps1'); " +
                    "Invoke-WebRequest -UseBasicParsing -Uri 'https://aspire.dev/install.ps1' -OutFile $installer -ErrorAction Stop; " +
                    $"& $installer -InstallPath '{installPath.Replace("'", "''", StringComparison.Ordinal)}'{(version is null ? "" : $" -Version '{version}'")}; if (-not $?) {{ exit 1 }}; exit $LASTEXITCODE";

                return new ProcessSpec { FileName = "powershell.exe", Arguments = ["-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script], Environment = new Dictionary<string, string?> { ["PSModulePath"] = null }, Timeout = TimeSpan.FromMinutes(10) };
            }

            var shell = $"set -e; installer=\"$(mktemp -d)/aspire-install.sh\"; curl -fsSL -o \"$installer\" https://aspire.dev/install.sh; bash \"$installer\" --install-path '{installPath.Replace("'", "'\\''", StringComparison.Ordinal)}'{(version is null ? "" : $" --version '{version}'")}";

            return new ProcessSpec { FileName = "/bin/sh", Arguments = ["-c", shell], Timeout = TimeSpan.FromMinutes(10) };
        }

        private static Version Normalize(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));

        private const string TelemetryOptOut = "ASPIRE_CLI_TELEMETRY_OPTOUT";

        public override string? Telemetry => "the Aspire CLI's telemetry";

        /// <summary>
        /// Its only switch is an environment variable (https://aspire.dev/reference/cli/microsoft-collected-cli-telemetry/), which goes in the
        /// shell profile Aspire's installer has just added its PATH line to on macOS and Linux.
        /// </summary>
        public override Task<string?> TurnOffTelemetryAsync(ToolContext context, CancellationToken cancellationToken)
            => TurnOffWithVariableAsync(context, TelemetryOptOut, "true", "the Aspire CLI's telemetry", cancellationToken);
    }

    /// <summary>
    /// Turns a tool's telemetry off with the environment variable that is its only switch: among the user's variables on Windows, and on
    /// macOS and Linux in the shell's profile (<see cref="ShellProfile"/>, or the shell's first when there's none yet), once, however
    /// often bit installs the tool. The rest of the run gets it too.
    /// </summary>
    private static async Task<string?> TurnOffWithVariableAsync(ToolContext context, string variable, string value, string telemetry, CancellationToken cancellationToken)
    {
        if (context.Environment.GetVariable(variable) is not null)
            return null;

        if (context.Environment.IsWindows)
        {
            await TurnOffWithAsync(context, "setx", [variable, value], cancellationToken);
        }
        else
        {
            var profile = ShellProfile(context.Environment) ?? ShellProfiles(context.Environment)[0];
            var line = profile.EndsWith(".fish", StringComparison.Ordinal) ? $"set -gx {variable} {value}" : $"export {variable}={value}";
            var text = File.Exists(profile) ? await File.ReadAllTextAsync(profile, cancellationToken) : "";

            if (text.Split('\n').Any(l => l.Trim() == line) is false)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(profile)!);
                var separator = text.Length == 0 || text.EndsWith('\n') ? "" : "\n";
                await File.AppendAllTextAsync(profile, $"{separator}\n# Added by bit: turns off {telemetry}\n{line}\n", cancellationToken);
            }
        }

        context.Environment.SetVariable(variable, value);
        return null;
    }

    /// <summary>
    /// The profile an installer like Aspire's install.sh adds its PATH line to: the first of its shell's profiles that exists. A system-wide
    /// one, like /etc/profile, isn't the user's to edit.
    /// </summary>
    internal static string? ShellProfile(CliEnvironment environment) => ShellProfiles(environment).FirstOrDefault(File.Exists);

    private static string[] ShellProfiles(CliEnvironment environment)
    {
        var home = environment.HomeDirectory;
        var config = environment.GetVariable("XDG_CONFIG_HOME") is { Length: > 0 } xdg ? xdg : Path.Combine(home, ".config");

        return Path.GetFileName(environment.GetVariable("SHELL") ?? "bash") switch
        {
            "zsh" when environment.GetVariable("ZDOTDIR") is { Length: > 0 } zsh => [Path.Combine(zsh, ".zshrc"), Path.Combine(zsh, ".zshenv")],
            "zsh" => [Path.Combine(home, ".zshrc"), Path.Combine(home, ".zshenv"), Path.Combine(config, "zsh", ".zshrc"), Path.Combine(config, "zsh", ".zshenv")],
            "fish" => [Path.Combine(config, "fish", "config.fish")],
            "sh" or "dash" or "ash" => [Path.Combine(home, ".profile")],
            _ => [Path.Combine(home, ".bashrc"), Path.Combine(home, ".bash_profile"), Path.Combine(home, ".profile"), Path.Combine(config, "bash", ".bashrc"), Path.Combine(config, "bash", ".bash_profile")]
        };
    }

    private sealed class DevCertificateTool : Tool
    {
        public override string Id => "dev-cert";

        public override string Name => "HTTPS development certificate";

        public override bool AppliesInCi(ToolContext context) => context.Environment.IsLinux;

        public override string Why(ToolContext context) => "lets browsers trust https://localhost, where the app and the Aspire dashboard run";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            // On Linux its answer is no until this folder is in the variable, also right after it was trusted
            var trust = context.Environment.IsLinux
                ? new Dictionary<string, string?> { ["SSL_CERT_DIR"] = $"{context.Environment.HomeDirectory}/.aspnet/dev-certs/trust:{context.Environment.GetVariable("SSL_CERT_DIR") ?? "/usr/lib/ssl/certs"}" }
                : null;
            var result = await context.RunAsync("dotnet", ["dev-certs", "https", "--check", "--trust"], cancellationToken, environment: trust);
            return result.Succeeded ? ToolStatus.Installed() : ToolStatus.Missing("not trusted");
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => new()
        {
            ToolId = Id,
            Title = "Trust the HTTPS development certificate",
            Interactive = context.Environment.IsLinux is false,
            PromptNotice = context.Environment.Os switch
            {
                HostOs.Windows => "Windows will ask you to trust a certificate, so your browser opens https://localhost without a warning",
                HostOs.MacOS => "macOS will ask for your password to trust a certificate, so your browser opens https://localhost without a warning",
                _ => null
            },
            Optional = true,
            Partial = context.Environment.IsLinux
                ? new PartialSuccess(4, "for some clients", "For .NET clients, add ~/.aspnet/dev-certs/trust to SSL_CERT_DIR")
                : null,
            AfterInstall = null,
            Commands = [new ProcessSpec { FileName = "dotnet", Arguments = ["dev-certs", "https", "--trust"], Interactive = context.Environment.IsLinux is false, Timeout = TimeSpan.FromMinutes(5) }]
        };
    }

    private sealed class LongPathsTool : Tool
    {
        private const string Key = @"SYSTEM\CurrentControlSet\Control\FileSystem";

        public override string Id => "long-paths";

        public override string Name => "Windows long paths";

        public override bool AppliesTo(ToolContext context) => context.Environment.IsWindows;

        public override string Why(ToolContext context) => "MAUI builds and npm packages can exceed the 260 character path limit";

        public override bool IsNeeded(ToolContext context) => true;

        public override Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(OperatingSystem.IsWindows() && IsEnabled() ? ToolStatus.Installed() : ToolStatus.Missing());
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static bool IsEnabled()
        {
            using var key = Registry.LocalMachine.OpenSubKey(Key);
            return key?.GetValue("LongPathsEnabled") is int value && value == 1;
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => new()
        {
            ToolId = Id,
            Title = "Enable Windows long paths",
            Elevation = Elevation.Admin,
            Commands = [new ProcessSpec { FileName = "reg.exe", Arguments = ["add", $@"HKLM\{Key}", "/v", "LongPathsEnabled", "/t", "REG_DWORD", "/d", "1", "/f"] }]
        };
    }

    private sealed class HypervisorPlatformTool : Tool
    {
        public override string Id => "hypervisor-platform";

        public override string Name => "Windows Hypervisor Platform";

        public override bool AppliesInCi(ToolContext context) => false;

        public override bool AppliesTo(ToolContext context) => context.Environment.IsWindows && context.Needs.Platforms.Contains(Platform.Android);

        public override string Why(ToolContext context) => "lets the Android emulator run with hardware acceleration next to WSL and Docker";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            return await WindowsFeatureEnabledAsync(context, "HypervisorPlatform", cancellationToken) ? ToolStatus.Installed() : ToolStatus.Missing();
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => EnableWindowsFeature(Id, Name, "HypervisorPlatform");

        public override string? ManualInstructions(ToolContext context) => "https://learn.microsoft.com/dotnet/maui/android/emulator/hardware-acceleration";
    }

    private sealed class DeveloperModeTool : Tool
    {
        private const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock";

        public override string Id => "developer-mode";

        public override string Name => "Windows developer mode";

        public override bool AppliesInCi(ToolContext context) => false;

        public override bool AppliesTo(ToolContext context) => context.Environment.IsWindows && context.Needs.NeedsMaui;

        public override string Why(ToolContext context) => "runs the Windows version of the MAUI app from VS and VS Code";

        public override Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(OperatingSystem.IsWindows() && IsEnabled() ? ToolStatus.Installed() : ToolStatus.Missing());
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static bool IsEnabled()
        {
            using var key = Registry.LocalMachine.OpenSubKey(Key);
            return key?.GetValue("AllowDevelopmentWithoutDevLicense") is int value && value == 1;
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => new()
        {
            ToolId = Id,
            Title = "Turn on Windows developer mode",
            Elevation = Elevation.Admin,
            Commands = [new ProcessSpec { FileName = "reg.exe", Arguments = ["add", $@"HKLM\{Key}", "/v", "AllowDevelopmentWithoutDevLicense", "/t", "REG_DWORD", "/d", "1", "/f"] }]
        };
    }

    private sealed class PythonTool : Tool
    {
        public override string Id => "python";

        public override string Name => "Python 3";

        public override bool AppliesTo(ToolContext context) => context.Environment.IsLinux && context.Needs.NativeWebAssembly;

        public override string Why(ToolContext context) => "the web app's Release build runs Emscripten, which needs it";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var result = await context.RunAsync("python3", ["--version"], cancellationToken);
            return result.Succeeded ? ToolStatus.Installed(ParseVersion(result.Output)?.ToString()) : ToolStatus.Missing();
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => context.PackageManagers.LinuxInstall(Id, "Install Python 3", "python3", "python3", "python");

        public override string? ManualInstructions(ToolContext context) => "https://www.python.org/downloads/";
    }

    private sealed class LinuxAppTool : Tool
    {
        public override string Id => "gtk";

        public override string Name => "GTK 4 and WebKitGTK 6.0";

        public override bool AppliesTo(ToolContext context) => context.Environment.IsLinux && context.Needs.Platforms.Contains(Platform.Linux);

        public override bool AppliesInCi(ToolContext context) => false;

        public override string Why(ToolContext context) => "the Linux app runs on them, with libsecret's secret-tool for its secure storage and xdg-utils for opening links";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var (libraries, commands) = await MissingForLinuxAppAsync(context.Runner, cancellationToken);
            return libraries.Count + commands.Count == 0 ? ToolStatus.Installed() : ToolStatus.Missing($"no {string.Join(", ", libraries.Concat(commands))}");
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => context.PackageManagers.LinuxInstall(Id, "Install GTK 4, WebKitGTK 6.0, secret-tool and xdg-utils",
            "libgtk-4-1 libwebkitgtk-6.0-4 libsecret-tools xdg-utils", "gtk4 webkitgtk6.0 libsecret xdg-utils", "gtk4 webkitgtk-6.0 libsecret xdg-utils");

        public override string? ManualInstructions(ToolContext context) => "Install GTK 4.12 or newer, WebKitGTK 6.0, libsecret's secret-tool and xdg-utils with your distribution's package manager.";
    }

    private sealed class XcodeTool : Tool
    {
        public override string Id => "xcode";

        public override string Name => "Xcode";

        public override bool AppliesTo(ToolContext context) => context.Environment.IsMacOS && context.Needs.NeedsMaui;

        public override string Why(ToolContext context) => "builds the iOS and macOS apps";

        public override bool IsNeeded(ToolContext context) => true;

        public override async Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            var result = await context.RunAsync("xcodebuild", ["-version"], cancellationToken);
            return result.Succeeded ? ToolStatus.Installed(ParseVersion(result.Output)?.ToString()) : ToolStatus.Missing();
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => null;

        public override string? ManualInstructions(ToolContext context) => "Install Xcode from the App Store, open it once, then run: sudo xcode-select -s /Applications/Xcode.app";
    }

    private sealed class VsCodeTool : Tool
    {
        public override string Id => "vscode";

        public override string Name => "VS Code";

        public override string Why(ToolContext context) => "a code editor with the C#, Aspire and AI extensions the project recommends";

        public override bool IsNeeded(ToolContext context) => context.Needs.Ide is IdeLocator.VsCode
            || (context.Needs.Ide is null && context.Environment.IsCI is false && context.Environment.IsDevContainer is false);

        public override Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(IdeLocator.FindVsCode(context.Environment, context.Runner) is null ? ToolStatus.Missing() : ToolStatus.Installed());
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => context.Environment.Os switch
        {
            HostOs.Windows => context.PackageManagers.WingetInstall(Id, "Install VS Code", "Microsoft.VisualStudioCode", admin: false),
            HostOs.MacOS => context.PackageManagers.BrewInstall(Id, "Install VS Code", "visual-studio-code", cask: true),
            _ when context.PackageManagers.Snap is not null => new ToolAction
            {
                ToolId = Id,
                Title = "Install VS Code",
                Elevation = Elevation.Sudo,
                Commands = [PackageManagers.Sudo("snap", "install", "code", "--classic")]
            },
            _ => null
        };

        public override string? ManualInstructions(ToolContext context) => "https://code.visualstudio.com/download";
    }

    /// <summary>
    /// bit's own cloudflared, which bit share runs, installed up front so the first bit share gives its link in seconds, as the
    /// project's AGENTS.md has an agent offer one whenever it hands over a local address. It runs with automatic updates off.
    /// </summary>
    private sealed class CloudflaredTool : Tool
    {
        public override string Id => "cloudflared";

        public override string Name => "cloudflared";

        public override bool AppliesTo(ToolContext context) => context.Environment.IsDevContainer is false && Cloudflared.ReleaseFile(context.Environment) is not null;

        public override bool AppliesInCi(ToolContext context) => false;

        public override string Why(ToolContext context) => "bit share runs it to give a local address a link that opens on a phone or another computer, through Cloudflare and under its terms";

        public override bool IsNeeded(ToolContext context) => true;

        public override bool IsRequired(ToolContext context) => false;

        public override Task<ToolStatus> DetectAsync(ToolContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(Cloudflared.IsInstalled(context.Environment) ? ToolStatus.Installed(Cloudflared.Version) : ToolStatus.Missing());
        }

        public override ToolAction? PlanInstall(ToolContext context, ToolStatus status) => new()
        {
            ToolId = Id,
            Title = $"Install cloudflared {Cloudflared.Version}",
            Commands = [],
            Download = (handler, progress, cancellationToken) => Cloudflared.EnsureAsync(context.Environment, handler, cancellationToken, received => progress(received.ToString()))
        };
    }
}
