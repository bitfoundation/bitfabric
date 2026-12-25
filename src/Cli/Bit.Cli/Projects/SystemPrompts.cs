using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Bit.Cli.Projects;

/// <summary>The windows the operating system opens over the terminal: bit says each one is coming, then goes on by itself.</summary>
public static class SystemPrompts
{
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

    /// <summary>
    /// Windows Firewall asks about a program the first time it listens beyond this machine, and keeps the answer as a rule, a
    /// block when it's cancelled. So bit says so only for a program that has no rule yet.
    /// </summary>
    public static async Task GiveFirewallNoticeAsync(CliServices cli, string program, Func<string, bool> isProgram, string cancelIsFine, CancellationToken cancellationToken)
    {
        if (cli.Environment.IsWindows is false || cli.HasTerminal is false || cli.FirewallPrograms().Any(isProgram))
            return;

        cli.Console.Warn($"Windows Firewall may ask about {program}. {cancelIsFine}");
        await GiveNoticeAsync(cli, $"Windows Firewall may ask about {program}", null, cancellationToken);
    }

    public static IReadOnlyList<string> FirewallPrograms() => OperatingSystem.IsWindows() ? ReadFirewallPrograms() : [];

    [SupportedOSPlatform("windows")]
    private static IReadOnlyList<string> ReadFirewallPrograms()
    {
        using var rules = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules");

        return rules is null ? [] : [.. rules.GetValueNames().Select(name => rules.GetValue(name) as string).OfType<string>().Select(ProgramOf).OfType<string>()];
    }

    /// <summary>The program of a rule as Windows stores it, such as <c>v2.10|Action=Allow|Dir=In|App=C:\tools\adb.exe|Name=adb|</c>.</summary>
    public static string? ProgramOf(string rule)
    {
        const string app = "App=";
        return rule.Split('|').FirstOrDefault(part => part.StartsWith(app, StringComparison.OrdinalIgnoreCase))?[app.Length..];
    }
}
