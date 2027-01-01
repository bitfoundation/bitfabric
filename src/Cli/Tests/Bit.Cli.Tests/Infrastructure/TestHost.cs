using System.Runtime.InteropServices;
using Bit.Cli.Infrastructure;
using Bit.Cli.Templates;
using Spectre.Console.Testing;

namespace Bit.Cli.Tests.Infrastructure;

public sealed class TestHost : IDisposable
{
    // An install changes the PATH of the whole process
    private readonly string? path = System.Environment.GetEnvironmentVariable("PATH");

    /// <param name="realProcesses">Runs the commands bit starts for real, instead of answering them from <see cref="Runner"/>.</param>
    /// <param name="checksLicenses">
    /// Checks the project's license before a command, as bit does. Off for the tests of everything else, whose projects
    /// have no license (See LicenseTests).
    /// </param>
    public TestHost(HostOs? os = null, IDictionary<string, string>? variables = null, IPrompter? prompter = null, bool realProcesses = false, bool checksLicenses = false)
    {
        Root = Directory.CreateTempSubdirectory("bit-cli-tests-").FullName;
        Home = Directory.CreateDirectory(Path.Combine(Root, "home")).FullName;
        WorkingDirectory = Directory.CreateDirectory(Path.Combine(Root, "work")).FullName;

        var allVariables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["PATH"] = "",
            ["ProgramFiles"] = Path.Combine(Root, "ProgramFiles"),
            ["ProgramFiles(x86)"] = Path.Combine(Root, "ProgramFilesX86"),
            ["LOCALAPPDATA"] = Path.Combine(Root, "LocalAppData"),
            ["APPDATA"] = Path.Combine(Root, "AppData"),
            ["XDG_CONFIG_HOME"] = Path.Combine(Root, "config")
        };

        foreach (var (key, value) in variables ?? new Dictionary<string, string>())
        {
            allVariables[key] = value;
        }

        Environment = new CliEnvironment
        {
            Os = os ?? (OperatingSystem.IsWindows() ? HostOs.Windows : OperatingSystem.IsMacOS() ? HostOs.MacOS : HostOs.Linux),
            Architecture = Architecture.X64,
            HomeDirectory = Home,
            CurrentDirectory = WorkingDirectory,
            Variables = allVariables,
            IsInputRedirected = true,
            IsOutputRedirected = true
        };

        Out = new TestConsole().Width(140);
        Error = new TestConsole().Width(140);
        Console = new CliConsole(Out, Error);
        Services = new CliServices(Environment, Console, prompter, realProcesses ? new ProcessRunner(Environment, CliLog.None) : Runner);
        Services.License.ChecksCommands = checksLicenses;
        // No test reaches bit Fabric: one that asks it for a license gets bit Fabric of its own (See FakeBitFabric).
        Services.License.Http = BitFabric;
        // Every name resolves at once, so bit share's tests don't wait on DNS for a link that's made up
        Services.ResolvesHost = (_, _) => Task.FromResult(true);
        // No test downloads a tool, such as the cloudflared bit setup installs, unless it answers the download itself
        Services.Http = new Offline();
        // No test opens Windows' administrator prompt: a test that needs the permission gives it itself
        Services.StartAdministrator = _ => Task.FromResult<(Bit.Cli.Tools.AdministratorSession?, bool)>((null, true));
        Services.PromptNotice = TimeSpan.Zero;
        Services.FirewallPrograms = () => [];
    }

    private sealed class Offline : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException($"The tests are offline: {request.RequestUri}");
    }

    /// <summary>What answers bit's requests to bit Fabric: nothing, as offline, until a test sets it up.</summary>
    public FakeBitFabric BitFabric { get; } = new();

    public string Root { get; }

    public string Home { get; }

    public string WorkingDirectory { get; }

    public CliEnvironment Environment { get; }

    public TestConsole Out { get; }

    public TestConsole Error { get; }

    public CliConsole Console { get; }

    public FakeProcessRunner Runner { get; } = new();

    public CliServices Services { get; }

    public string Output => Out.Output + Error.Output;

    public string FlatOutput => System.Text.RegularExpressions.Regex.Replace(Output.Replace("│", " ", StringComparison.Ordinal), @"\s+", " ");

    public void AllToolsInstalled()
    {
        Runner.On("git", "--version", 0, "git version 2.47.1");
        Runner.On("node", "--version", 0, $"v{TemplateRequirements.Embedded.NodeMajor ?? 24}.9.0");
        Runner.On("docker", "version", 0, "28.5.1");
        Runner.On("aspire", "--version", 0, TemplateRequirements.Embedded.Aspire?.ToString() ?? "13.6.0");
        Runner.On("dotnet", "--version", 0, TemplateRequirements.Embedded.Sdk?.Version ?? "11.0.100");
        Runner.On("dotnet", "nuget list source", 0, "Registered Sources:\n  1.  nuget.org [Enabled]\n      https://api.nuget.org/v3/index.json\n");
        Runner.Executables["code"] = typeof(TestHost).Assembly.Location;
        Runner.Executables["curl"] = "/usr/bin/curl";
        GiveCloudflared();
    }

    /// <summary>Has the dynamic linker know the libraries Playwright's Chromium needs, as on a desktop Linux.</summary>
    public void HasBrowserLibraries() =>
        Runner.On("ldconfig", "-p", 0, string.Join('\n', Projects.AdministratorNeeds.BrowserLibraries.Select(library => $"\t{library} (libc6,x86-64) => /lib/x86_64-linux-gnu/{library}")));

    /// <summary>Has sudo ask for its password, which the user gives or doesn't.</summary>
    public void AsksForASudoPassword(bool given = true)
    {
        Runner.Executables["sudo"] = "/usr/bin/sudo";
        Runner.On("sudo", "-n true", 1, "sudo: a password is required");
        Runner.On("sudo", "-v", _ =>
        {
            if (given)
            {
                Runner.On("sudo", "-n true", 0);
            }

            return new ProcessResult { ExitCode = given ? 0 : 1 };
        });
    }

    /// <summary>Puts a stand-in for bit's own cloudflared, and its settings, in bit's tools folder, where bit share runs it from.</summary>
    public void GiveCloudflared()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Bit.Cli.Tools.Cloudflared.ExecutablePath(Environment))!);
        File.WriteAllText(Bit.Cli.Tools.Cloudflared.ExecutablePath(Environment), "");
        File.WriteAllText(Bit.Cli.Tools.Cloudflared.ConfigPath(Environment), "");
    }

    public async Task<int> RunAsync(params string[] args)
    {
        var root = CliApp.BuildRootCommand(() => Services);

        return await CliApp.InvokeAsync(root, CliApp.Parse(root, args), Services, args, new System.CommandLine.InvocationConfiguration { EnableDefaultExceptionHandler = false, Output = Out.Profile.Out.Writer, Error = Error.Profile.Out.Writer });
    }

    public void Dispose()
    {
        System.Environment.SetEnvironmentVariable("PATH", path);

        try
        {
            foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static string RepositoryFile(params string[] parts)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine([directory.FullName, .. parts]);

            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException(string.Join('/', parts));
    }
}
