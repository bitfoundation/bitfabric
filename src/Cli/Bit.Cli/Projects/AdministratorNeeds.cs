using Bit.Cli.Infrastructure;
using Bit.Cli.Templates;
using Bit.Cli.Tools;
using Microsoft.Win32;
using Spectre.Console;

namespace Bit.Cli.Projects;

/// <summary>Something administrator rights are needed for, and the commands <c>sudo</c> runs for it.</summary>
public sealed record AdministratorNeed(string Name, params IReadOnlyList<string> Commands);

/// <summary>The steps that need administrator rights: bit names them, asks for the rights once before the first one, and gives them back after the last.</summary>
public static class AdministratorNeeds
{
    public const string Notice = "Windows will ask for administrator permission";

    /// <summary>The libraries of the system Playwright's Chromium starts with, by the names the dynamic linker knows them by.</summary>
    public static readonly IReadOnlyList<string> BrowserLibraries = ["libasound.so.2", "libatk-1.0.so.0", "libatk-bridge-2.0.so.0", "libatspi.so.0", "libcairo.so.2", "libcups.so.2", "libgbm.so.1", "libnspr4.so", "libnss3.so", "libpango-1.0.so.0", "libXcomposite.so.1", "libXdamage.so.1", "libXfixes.so.3", "libxkbcommon.so.0", "libXrandr.so.2"];

    public static async Task<IReadOnlyList<AdministratorNeed>> FindAsync(CliServices cli, IReadOnlyList<ToolCheck> tools, ToolNeeds needs, bool workloads, bool browser, CancellationToken cancellationToken)
    {
        if (cli.Environment.IsElevated || cli.HasTerminal is false || cli.Administrator is not null || cli.AdministratorDeclined || (cli.Environment.IsWindows is false && cli.Runner.FindExecutable("sudo") is null))
            return [];

        var found = tools.Where(t => NeedsIt(t.Action)).Select(t => new AdministratorNeed(t.Tool.Name, CommandsOf(cli, t.Action!))).ToList();

        if (workloads && await cli.Console.RunWithStatusAsync("Checking what needs administrator rights", _ => BuildSupportNeedsItAsync(cli, tools, needs, cancellationToken)))
        {
            found.Add(new(Platforms.BuildSupport(needs.Platforms), "dotnet workload install"));
        }

        // Its step finds out whether anything is missing, and asks then
        if (found.Count > 0 && workloads && cli.Environment.IsWindows && Platforms.BuildsSolution(needs.Platforms) && AndroidSdkNeedsIt(cli.Environment))
        {
            found.Add(new("the Android SDK"));
        }

        if (browser && cli.Environment.IsLinux && cli.Runner.FindExecutable("apt-get") is not null && await HasBrowserLibrariesAsync(cli, cancellationToken) is false)
        {
            found.Add(new("Chromium's system libraries", "playwright install-deps chromium"));
        }

        return found;
    }

    public static async Task StartAsync(CliServices cli, IReadOnlyList<AdministratorNeed> needs, CancellationToken cancellationToken)
    {
        if (needs.Count == 0)
            return;

        if (cli.Environment.IsWindows)
        {
            await AskAsync(cli, cancellationToken);
        }
        else
        {
            await AskForSudoAsync(cli, needs, cancellationToken);
        }

        if (cli.AdministratorDeclined)
        {
            var outcome = cli.Environment.IsWindows ? "Administrator permission was declined, so these are left to you" : "sudo didn't accept the password, so these are left to you";
            cli.Console.Out.MarkupLine($"  [yellow]{cli.Console.WarnSymbol}[/] {outcome}: {Names(needs)}.");
        }
    }

    public static void WriteNote(CliServices cli, IReadOnlyList<AdministratorNeed> needs)
    {
        if (needs.Count == 0)
            return;

        var asks = cli.Environment.IsWindows ? "Windows will ask once for administrator permission (UAC; No leaves them to you)" : "sudo may ask once for your password";
        cli.Console.Out.MarkupLine($"[yellow]{cli.Console.WarnSymbol}[/] {asks}, for: {Names(needs)}.");
    }

    public static bool NeedsIt(ToolAction? action) => action?.Elevation is Elevation.Admin or Elevation.Sudo;

    public static IReadOnlyList<string> CommandsOf(CliServices cli, ToolAction action) => [.. action.ByHand.Select(command => command.ShellCommandLine(cli.Environment.Os))];

    /// <summary>Asks for the rights some tools need before they are installed.</summary>
    public static async Task AskForToolsAsync(CliServices cli, IReadOnlyList<ToolCheck> tools, ToolNeeds needs, CancellationToken cancellationToken)
    {
        var found = await FindAsync(cli, tools, needs, workloads: false, browser: false, cancellationToken);
        WriteNote(cli, found);
        await StartAsync(cli, found, cancellationToken);
    }

    public static async Task AskAsync(CliServices cli, CancellationToken cancellationToken)
    {
        await SystemPrompts.GiveNoticeAsync(cli, Notice, null, cancellationToken);

        (cli.Administrator, cli.AdministratorDeclined) = await cli.Console.RunWithStatusAsync("Waiting for administrator permission (Windows asks once)", _ => cli.StartAdministrator(cancellationToken));
    }

    /// <summary>
    /// Whether commands can run with sudo: bit asks for its password once, at a terminal, after listing the commands, and renews it until <see cref="EndAsync"/>.
    /// </summary>
    public static async Task<bool> AskForSudoAsync(CliServices cli, IReadOnlyList<AdministratorNeed> needs, CancellationToken cancellationToken)
    {
        if (cli.Environment.IsElevated || cli.Sudo is not null)
            return true;

        if (cli.AdministratorDeclined)
            return false;

        if (await SudoWorksAsync(cli, cancellationToken) is false)
        {
            if (cli.HasTerminal is false || cli.Runner.FindExecutable("sudo") is null)
                return false;

            cli.Console.Out.WriteLine();
            cli.Console.Out.MarkupLine("[bold]These run with sudo, which asks once for your password on this computer; it may show nothing while you type it:[/]");

            foreach (var need in needs)
            {
                cli.Console.Out.MarkupLine($"  {Markup.Escape(need.Name)}");

                foreach (var command in need.Commands)
                {
                    cli.Console.Out.MarkupLine($"    [grey]sudo {Markup.Escape(command)}[/]");
                }
            }

            var allowed = await cli.Runner.RunAsync(new ProcessSpec { FileName = "sudo", Arguments = ["-v"], Interactive = true }, cancellationToken);
            cli.Console.Out.WriteLine();

            if (allowed.Succeeded is false)
            {
                cli.AdministratorDeclined = true;
                return false;
            }
        }

        cli.Sudo = new SudoSession(cli.Runner);
        return true;
    }

    /// <summary>Whether sudo runs a command without asking for a password.</summary>
    public static async Task<bool> SudoWorksAsync(CliServices cli, CancellationToken cancellationToken) =>
        cli.Runner.FindExecutable("sudo") is not null
        && (await cli.Runner.RunAsync(new ProcessSpec { FileName = "sudo", Arguments = ["-n", "true"], Timeout = TimeSpan.FromSeconds(10) }, cancellationToken)).Succeeded;

    public static async Task<bool> HasBrowserLibrariesAsync(CliServices cli, CancellationToken cancellationToken)
    {
        var known = await cli.Runner.RunAsync(new ProcessSpec { FileName = "/sbin/ldconfig", Arguments = ["-p"], Timeout = TimeSpan.FromSeconds(10) }, cancellationToken);
        return BrowserLibraries.All(library => known.Output.Contains($"{library} ", StringComparison.Ordinal));
    }

    public static async Task EndAsync(CliServices cli)
    {
        if (cli.Sudo is { } sudo)
        {
            cli.Sudo = null;
            await sudo.DisposeAsync();
        }

        if (cli.Administrator is { } session)
        {
            cli.Administrator = null;
            await session.DisposeAsync();
        }
    }

    public static bool DotnetNeedsIt(CliServices cli) => ToolCatalog.DotnetRoot(cli.Runner) is { } root && Directory.Exists(root) && CanWrite(root) is false;

    public static bool AndroidSdkNeedsIt(CliEnvironment environment) => AndroidSdkDirectory(environment) is { } directory && CanWrite(directory) is false;

    public static string? AndroidSdkDirectory(CliEnvironment environment)
    {
        foreach (var variable in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
        {
            if (environment.GetVariable(variable) is { Length: > 0 } fromVariable && Directory.Exists(fromVariable))
                return fromVariable;
        }

        if (OperatingSystem.IsWindows())
        {
            foreach (var (hive, key, value) in new[] { (Registry.CurrentUser, @"SOFTWARE\Xamarin\MonoAndroid", "PrivateAndroidSdkPath"), (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Android SDK Tools", "Path"), (Registry.LocalMachine, @"SOFTWARE\Android SDK Tools", "Path") })
            {
                using var opened = hive.OpenSubKey(key);

                if (opened?.GetValue(value) is string fromRegistry && Directory.Exists(fromRegistry))
                    return fromRegistry;
            }
        }

        foreach (var candidate in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Android", "android-sdk"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk") })
        {
            if (Directory.Exists(candidate))
                return candidate;
        }

        return null;
    }

    public static bool CanWrite(string directory)
    {
        try
        {
            using (File.Create(Path.Combine(directory, $".bit-write-check-{Guid.NewGuid():N}"), 1, FileOptions.DeleteOnClose))
            {
            }

            return true;
        }
        catch (Exception exp) when (exp is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>Projects that build like the template's web app and native apps, for a machine that has no project yet.</summary>
    private static IEnumerable<string> WorkloadProbes(string folder, string targetFramework, IReadOnlySet<Platform> platforms, HostOs os)
    {
        var web = Path.Combine(folder, "web.csproj");
        File.WriteAllText(web, $"""<Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly"><PropertyGroup><TargetFramework>{targetFramework}</TargetFramework><WasmBuildNative>true</WasmBuildNative></PropertyGroup></Project>""");
        yield return web;

        if (Platforms.BuildsSolution(platforms) is false)
            yield break;

        string[] targets = os switch
        {
            HostOs.Windows => ["android", "ios", "maccatalyst", "windows10.0.19041.0"],
            HostOs.MacOS => ["android", "ios", "maccatalyst"],
            _ => ["android"]
        };
        var maui = Path.Combine(folder, "maui.csproj");
        File.WriteAllText(maui, $"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFrameworks>{string.Join(';', targets.Select(target => $"{targetFramework}-{target}"))}</TargetFrameworks><UseMaui>true</UseMaui></PropertyGroup></Project>""");
        yield return maui;
    }

    private static string Names(IReadOnlyList<AdministratorNeed> needs) => Markup.Escape(string.Join(", ", needs.Select(need => need.Name)));

    private static async Task<bool> BuildSupportNeedsItAsync(CliServices cli, IReadOnlyList<ToolCheck> tools, ToolNeeds needs, CancellationToken cancellationToken)
    {
        if (tools.Any(t => t.Tool.Id is "dotnet-sdk" && NeedsIt(t.Action)))
            return true;

        if (needs.Sdk is null || DotnetNeedsIt(cli) is false)
            return false;

        var folder = Directory.CreateTempSubdirectory("bit-workloads-").FullName;

        try
        {
            File.WriteAllText(Path.Combine(folder, "global.json"), needs.Sdk.GlobalJson);

            foreach (var probe in WorkloadProbes(folder, $"net{needs.Sdk.Channel}", needs.Platforms, cli.Environment.Os))
            {
                var check = await cli.Runner.RunAsync(new ProcessSpec { FileName = "dotnet", Arguments = Workloads.Arguments(probe), WorkingDirectory = folder, Timeout = TimeSpan.FromMinutes(5) }, cancellationToken);

                if (check.Succeeded is false || Workloads.ParseMissing(check.Output) is not { Count: 0 })
                    return true;
            }

            return false;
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
}
