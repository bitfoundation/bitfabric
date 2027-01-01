using Bit.Cli.Infrastructure;
using Bit.Cli.Telemetry;

namespace Bit.Cli;

public sealed class CliServices : IDisposable
{
    private readonly IPrompter? customPrompter;

    private bool systemAsksNothing;

    public CliServices(CliEnvironment environment, CliConsole console, IPrompter? prompter = null, IProcessRunner? runner = null, CliLog? log = null)
    {
        Environment = environment;
        Console = console;
        Log = log ?? CliLog.None;
        customPrompter = prompter;
        Prompter = prompter ?? (IsInteractive ? new SpectrePrompter(console.Out) : new NonInteractivePrompter());
        Runner = runner ?? new ProcessRunner(environment, Log);
        Settings = CliSettings.Load(environment);
        Telemetry = CliTelemetry.Disabled(TelemetryDecision.Resolve(environment, Settings, canSend: false));
        SelfUpdate = new SelfUpdate(this);
        StartAdministrator = cancellationToken => Tools.AdministratorSession.StartAsync(this, cancellationToken);
    }

    public CliEnvironment Environment { get; }

    public CliConsole Console { get; }

    public IPrompter Prompter { get; private set; }

    public CliLog Log { get; }

    public IProcessRunner Runner { get; }

    public CliSettings Settings { get; }

    public CliTelemetry Telemetry { get; set; }

    public SelfUpdate SelfUpdate { get; set; }

    public Licensing.LicenseOptions License { get; } = new();

    /// <summary>What answers the requests bit sends to the registries and GitHub; null sends them for real. The tests set it.</summary>
    public HttpMessageHandler? Http { get; set; }

    /// <summary>Whether a host name resolves to an address in DNS yet, such as the one of a new bit share link. The tests set it.</summary>
    public Func<string, CancellationToken, Task<bool>> ResolvesHost { get; set; } = async (host, cancellationToken) =>
    {
        try
        {
            return (await System.Net.Dns.GetHostAddressesAsync(host, cancellationToken)).Length > 0;
        }
        catch (System.Net.Sockets.SocketException)
        {
            return false;
        }
    };

    /// <summary>bit's VS Code extension, which bit's package carries (See <see cref="Extension.ExtensionInstaller"/>). The tests set it.</summary>
    public string VsCodeExtension { get; set; } = Path.Combine(AppContext.BaseDirectory, "vscode", "bit.vsix");

    /// <summary>What bit was given on its standard input, such as the refs git gives a pre-push hook; empty from a terminal. The tests set it.</summary>
    public Func<string> ReadStandardInput { get; set; } = () => System.Console.IsInputRedirected ? System.Console.In.ReadToEnd() : "";

    public IReadOnlyList<string> Arguments { get; set; } = [];

    public Tools.AdministratorSession? Administrator { get; set; }

    /// <summary>What keeps sudo from asking for the password again, once it was given.</summary>
    public Tools.SudoSession? Sudo { get; set; }

    public bool AdministratorDeclined { get; set; }

    /// <summary>Whether a tool installed in this run is in a folder the terminal bit runs in doesn't look in yet.</summary>
    public bool HasNewPath { get; set; }

    /// <summary>Asks Windows for administrator permission and starts bit's helper with it. The tests set it.</summary>
    public Func<CancellationToken, Task<(Tools.AdministratorSession? Session, bool Declined)>> StartAdministrator { get; set; }

    /// <summary>How long bit says that the system is about to open a prompt before it does. The tests set it.</summary>
    public TimeSpan PromptNotice { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>The programs Windows Firewall has a rule for. The tests set it.</summary>
    public Func<IReadOnlyList<string>> FirewallPrograms { get; set; } = Projects.SystemPrompts.FirewallPrograms;

    public bool NonInteractive { get; private set; }

    public bool IsInteractive => NonInteractive is false && HasTerminal;

    /// <summary>Whether somebody is there to answer what the system asks, such as sudo's password.</summary>
    public bool HasTerminal => systemAsksNothing is false
        && (customPrompter?.CanPrompt ?? Environment.IsCI is false && Environment.IsInputRedirected is false && Console.IsInteractive);

    /// <param name="systemToo">Whether what needs a password or administrator permission is left out too, rather than asked for.</param>
    public void DisablePrompts(bool systemToo = false)
    {
        NonInteractive = true;
        systemAsksNothing = systemToo;
        Prompter = new NonInteractivePrompter();
    }

    public int UsageError(string code, string message)
    {
        Telemetry.SetTag(TelemetryFields.UsageError, code);
        Console.Fail(message);
        return CliApp.ExitUsage;
    }

    public void Dispose()
    {
        Log.Dispose();
    }
}
