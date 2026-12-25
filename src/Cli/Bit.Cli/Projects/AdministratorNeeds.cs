using Bit.Cli.Infrastructure;
using Bit.Cli.Templates;
using Bit.Cli.Tools;
using Microsoft.Win32;
using Spectre.Console;

namespace Bit.Cli.Projects;

public static class AdministratorNeeds
{
    public const string Notice = "Windows will ask for administrator permission";

    public static async Task<IReadOnlyList<string>> FindAsync(CliServices cli, IReadOnlyList<ToolCheck> tools, ToolNeeds needs, bool setup, CancellationToken cancellationToken)
    {
        if (cli.Environment.IsWindows is false || cli.Environment.IsElevated || cli.HasTerminal is false)
            return [];

        var reasons = tools.Where(t => t.Action?.Elevation is Elevation.Admin).Select(t => t.Tool.Name).ToList();

        if (setup && await BuildSupportNeedsItAsync(cli, tools, needs, cancellationToken))
        {
            reasons.Add(Platforms.BuildSupport(needs.Platforms));
        }

        if (setup && Platforms.BuildsSolution(needs.Platforms) && AndroidSdkNeedsIt(cli.Environment))
        {
            reasons.Add("the Android SDK");
        }

        return reasons;
    }

    public static async Task StartAsync(CliServices cli, IReadOnlyList<string> reasons, CancellationToken cancellationToken)
    {
        if (reasons.Count == 0)
            return;

        await AskAsync(cli, cancellationToken);

        if (cli.AdministratorDeclined)
        {
            cli.Console.Out.MarkupLine($"  [yellow]{cli.Console.WarnSymbol}[/] Administrator permission was declined, so these steps run without it: {Markup.Escape(string.Join(", ", reasons))}.");
        }
    }

    public static void WriteNote(CliServices cli, IReadOnlyList<string> reasons)
    {
        cli.Console.Out.MarkupLine($"[yellow]{cli.Console.WarnSymbol}[/] Windows will ask once for administrator permission (UAC), for: {Markup.Escape(string.Join(", ", reasons))}.");
    }

    /// <summary>Gives the user time to read that the system's own prompt is coming, since it covers the terminal.</summary>
    public static async Task GiveNoticeAsync(CliServices cli, string notice, Action<string>? progress, CancellationToken cancellationToken)
    {
        if (cli.HasTerminal is false)
            return;

        async Task<bool> CountDownAsync(Action<string> report)
        {
            for (var left = cli.PromptNotice; left > TimeSpan.Zero; left -= TimeSpan.FromSeconds(1))
            {
                report($"in {left.TotalSeconds:0}s");
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            }

            return true;
        }

        if (progress is null)
        {
            await cli.Console.RunWithStatusAsync(notice, CountDownAsync);
        }
        else
        {
            await CountDownAsync(left => progress($"{notice} {left}"));
        }
    }

    public static async Task AskAsync(CliServices cli, CancellationToken cancellationToken)
    {
        await GiveNoticeAsync(cli, Notice, null, cancellationToken);

        (cli.Administrator, cli.AdministratorDeclined) = await cli.Console.RunWithStatusAsync("Waiting for administrator permission (Windows asks once)", _ => cli.StartAdministrator(cancellationToken));
    }

    public static async Task EndAsync(CliServices cli)
    {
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

    private static async Task<bool> BuildSupportNeedsItAsync(CliServices cli, IReadOnlyList<ToolCheck> tools, ToolNeeds needs, CancellationToken cancellationToken)
    {
        if (tools.Any(t => t.Tool.Id is "dotnet-sdk" && t.Action?.Elevation is Elevation.Admin))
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
