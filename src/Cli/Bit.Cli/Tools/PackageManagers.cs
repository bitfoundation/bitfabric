using Bit.Cli.Infrastructure;

namespace Bit.Cli.Tools;

public sealed record PackageManagers
{
    public string? Winget { get; init; }

    public string? Brew { get; init; }

    public string? Apt { get; init; }

    public string? Dnf { get; init; }

    public string? Pacman { get; init; }

    public string? Snap { get; init; }

    public bool HasSudo { get; init; }

    public string? Distribution { get; init; }

    public static PackageManagers Detect(CliEnvironment environment, IProcessRunner runner)
    {
        if (environment.IsWindows)
            return new PackageManagers { Winget = runner.FindExecutable("winget") };

        if (environment.IsMacOS)
        {
            return new PackageManagers
            {
                Brew = runner.FindExecutable("brew") ?? new[] { "/opt/homebrew/bin/brew", "/usr/local/bin/brew" }.FirstOrDefault(File.Exists),
                HasSudo = runner.FindExecutable("sudo") is not null
            };
        }

        return new PackageManagers
        {
            Apt = runner.FindExecutable("apt-get"),
            Dnf = runner.FindExecutable("dnf"),
            Pacman = runner.FindExecutable("pacman"),
            Snap = runner.FindExecutable("snap"),
            HasSudo = runner.FindExecutable("sudo") is not null || environment.IsElevated,
            Distribution = ReadDistribution()
        };
    }

    private static string? ReadDistribution()
    {
        try
        {
            return File.ReadLines("/etc/os-release").FirstOrDefault(l => l.StartsWith("ID=", StringComparison.Ordinal))?["ID=".Length..].Trim('"', '\'');
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public ToolAction? WingetInstall(string toolId, string title, string packageId, bool admin = true, string? afterInstall = null, string? version = null, string? installerArguments = null)
    {
        if (Winget is null)
            return null;

        return new ToolAction
        {
            ToolId = toolId,
            Title = title,
            Elevation = admin ? Elevation.Admin : Elevation.None,
            AfterInstall = afterInstall,
            SuccessExitCodes = [0, 3010, -1978335189],
            Commands =
            [
                new ProcessSpec
                {
                    FileName = "winget",
                    Arguments = ["install", "--id", packageId, "--exact", .. (version is null ? (string[])[] : ["--version", version]), "--source", "winget", .. (installerArguments is null ? (string[])["--silent"] : ["--override", installerArguments]), "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"],
                    Timeout = TimeSpan.FromMinutes(30)
                }
            ]
        };
    }

    public ToolAction? BrewInstall(string toolId, string title, string formula, bool cask = false, string? afterInstall = null)
    {
        if (Brew is null)
            return null;

        return new ToolAction
        {
            ToolId = toolId,
            Title = title,
            Interactive = cask,
            AfterInstall = afterInstall,
            Commands = [new ProcessSpec { FileName = Brew, Arguments = cask ? ["install", "--cask", formula] : ["install", formula], Timeout = TimeSpan.FromMinutes(30) }]
        };
    }

    public ToolAction? LinuxInstall(string toolId, string title, string aptPackages, string dnfPackages, string pacmanPackages, string? afterInstall = null)
    {
        var action = new ToolAction { ToolId = toolId, Title = title, Elevation = Elevation.Sudo, Commands = [], AfterInstall = afterInstall };

        return this switch
        {
            { Apt: not null } => action with
            {
                Commands = [Sudo("apt-get", [.. AptInstall, .. aptPackages.Split(' ')])],
                Fallback = [Sudo("sh", "-c", $"apt-get update; apt-get {string.Join(' ', AptInstall)} {aptPackages}")]
            },
            { Dnf: not null } => action with { Commands = [Sudo("dnf", ["install", "-y", .. dnfPackages.Split(' ')])] },
            { Pacman: not null } => action with { Title = $"{title}, with an update of the whole system", Commands = [Sudo("pacman", ["-Syu", "--noconfirm", "--needed", .. pacmanPackages.Split(' ')])] },
            _ => null
        };
    }

    /// <summary>Waits for another program that installs packages, such as the system's own updates, which a new machine runs first.</summary>
    public static readonly string[] AptInstall = ["-o", "DPkg::Lock::Timeout=300", "install", "-y"];

    public static ProcessSpec Sudo(string fileName, params string[] arguments)
    {
        return new ProcessSpec { FileName = fileName, Arguments = arguments, Timeout = TimeSpan.FromMinutes(30) };
    }
}
