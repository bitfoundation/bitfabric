using System.CommandLine;
using System.Globalization;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Sharing;
using Bit.Cli.Tools;
using Spectre.Console;

namespace Bit.Cli.Commands;

/// <summary>
/// bit share: a public https link to an address on this device, such as the app, the Workbench or the landing page, for a
/// phone, a tablet or a teammate. The name and the help say what it does rather than what carries it, which today is a
/// cloudflared quick tunnel (TryCloudflare), or a tunnel of the user's own on their Cloudflare domain for a fixed name.
/// </summary>
public static partial class ShareCommand
{
    private const string TryAgain = "If this device is online, wait a few minutes, then run bit share again.";

    private static readonly TimeSpan LinkWait = TimeSpan.FromMinutes(1);

    /// <summary>How long a new link's name gets to resolve in DNS before it's printed anyway.</summary>
    private static readonly TimeSpan ResolveWait = TimeSpan.FromSeconds(20);

    public static Command Create(Func<CliServices> services)
    {
        var addressArgument = new Argument<string>("port-or-address") { Description = "A port on this device, such as 5000 or 5000/boards, or an address on it, such as https://localhost:5001/boards. A path is kept in the link." };

        var hostnameOption = new Option<string?>("--hostname") { Description = "A name on your own domain in Cloudflare, such as dev.example.com, for a link that stays the same, which Sign in with Apple needs. It needs a Cloudflare account: the first time, Cloudflare's sign-in opens in the browser, where you pick the domain, and the key it gives stays with cloudflared in ~/.cloudflared. The name mustn't have a DNS record of its own yet.", HelpName = "name" };

        var allowedMailOption = new Option<string[]>("--allowed-mail") { Description = "Open the link only to these email addresses, or to every address of a domain written as \"*@example.com\", each after a code Cloudflare emails them; a sign-in lasts four hours. Repeat it, or separate them with commas, in quotes: \"alice@example.com,bob@example.com\". It needs no account, and doesn't go with --hostname: a link on your own domain is limited with Cloudflare Access, in your Cloudflare account.", HelpName = "email" };

        var command = new Command("share", "Give a port or address on this device a public https link that opens on any other device, such as a phone or a teammate's computer, and keep it open until Ctrl+C. Anyone who has the link can open it, unless --allowed-mail names who may.")
        {
            addressArgument,
            hostnameOption,
            allowedMailOption
        };

        command.SetAction((parseResult, cancellationToken) => RunAsync(services(), new ShareRequest(parseResult.GetValue(addressArgument)!, parseResult.GetValue(hostnameOption), parseResult.GetValue(allowedMailOption)), cancellationToken));

        return command;
    }

    internal sealed record ShareRequest(string Address, string? Hostname = null, IReadOnlyList<string>? AllowedMail = null);

    internal static async Task<int> RunAsync(CliServices cli, ShareRequest request, CancellationToken cancellationToken)
    {
        if (Target(request.Address) is not { } target)
            return cli.UsageError("address-invalid", $"'{request.Address}' is neither a port nor an http or https address. Pass the port the app listens on, such as 5000, or its address, such as https://localhost:5001.");

        var hostname = request.Hostname?.Trim().TrimEnd('.').ToLowerInvariant();

        if (hostname is not null && HostnameRegex().IsMatch(hostname) is false)
            return cli.UsageError("hostname-invalid", $"'{request.Hostname}' isn't a name on a domain, such as dev.example.com.");

        var allowedMail = (request.AllowedMail ?? []).SelectMany(m => m.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToList();

        var wrong = allowedMail is [] && request.AllowedMail is { Count: > 0 } ? "" : allowedMail.FirstOrDefault(m => AllowedMailRegex().IsMatch(m) is false);

        if (wrong is not null)
            return cli.UsageError("allowed-mail-invalid", $"'{wrong}' is neither an email address nor a domain's addresses written as \"*@example.com\".");

        if (hostname is not null && allowedMail.Count > 0)
            return cli.UsageError("allowed-mail-with-hostname", "--allowed-mail limits a link whose name bit share makes up. A link on your own domain is limited with Cloudflare Access, in your Cloudflare account, which bit share doesn't set up: leave out --hostname, or add an Access application for the name in Cloudflare.");

        var steps = new StepRunner(cli);

        if (Cloudflared.IsInstalled(cli.Environment) is false)
        {
            if (Cloudflared.ReleaseFile(cli.Environment) is null)
                return cli.UsageError("share-unsupported", $"bit share has nothing to run on {cli.Environment.Os} on {cli.Environment.Architecture}.");

            var downloading = $"Downloading cloudflared {Cloudflared.Version}, which makes the link, this one time";

            var got = await steps.RunAsync("share-download", downloading, async (progress, token) =>
            {
                using var ownHandler = cli.Http is null ? new HttpClientHandler() : null;
                var executable = await Cloudflared.EnsureAsync(cli.Environment, cli.Http ?? ownHandler!, token, cli.Console.IsInteractive ? received => progress(received.ToString()) : DownloadLines(cli, downloading));
                return StepResult.Succeeded($"Downloaded cloudflared {Cloudflared.Version}", Path.GetDirectoryName(executable));
            }, cancellationToken);

            if (got.Status is StepStatus.Failed)
                return CliApp.ExitFailed;
        }

        if (hostname is not null && File.Exists(Cloudflared.AccountKeyPath(cli.Environment)) is false)
        {
            var signedIn = await steps.RunAsync("share-sign-in", "Signing in to Cloudflare in your browser", async (_, token) =>
            {
                cli.Console.Dim($"    Cloudflare's page opens in your browser; pick the domain {hostname} is on there. cloudflared keeps the key Cloudflare gives it in {Cloudflared.AccountKeyPath(cli.Environment)}.");
                var login = await cli.Runner.RunAsync(Cloudflared.Login(cli.Environment) with { OnOutputLine = line => ShowLoginLine(cli, line) }, token);

                return File.Exists(Cloudflared.AccountKeyPath(cli.Environment))
                    ? StepResult.Succeeded("Signed in to Cloudflare")
                    : StepResult.Failed("Didn't sign in to Cloudflare", login.TimedOut ? "no sign-in in 15 minutes" : $"cloudflared exited with {login.ExitCode}", hint: "Run bit share again and finish the sign-in in the browser it opens.");
            }, cancellationToken, needsTerminal: true);

            if (signedIn.Status is StepStatus.Failed)
                return CliApp.ExitFailed;
        }

        if (await AnswersAsync(target, cancellationToken) is false)
        {
            cli.Console.StepWarning($"Nothing answers at {Authority(target)} yet, so the link shows an error page until something does.");
        }

        var cloudflared = Cloudflared.ExecutablePath(cli.Environment);
        await SystemPrompts.GiveFirewallNoticeAsync(cli, "cloudflared", program => program.Equals(cloudflared, StringComparison.OrdinalIgnoreCase),
            "Cancel is fine: the link needs no incoming connections.", cancellationToken);

        var tunnel = hostname is null ? Cloudflared.QuickTunnel(cli.Environment, target) : Cloudflared.NamedTunnel(cli.Environment, target, hostname);
        var announced = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var refused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new object();
        var link = hostname is null ? null : $"https://{hostname}";
        string? lastError = null;
        var connected = false;
        var shown = false;
        var lost = false;

        void OnLine(string line)
        {
            lock (gate)
            {
                link ??= Cloudflared.LinkIn(line);
                connected |= Cloudflared.IsConnected(line);
                lastError = Cloudflared.ErrorIn(line) ?? lastError;

                if (Cloudflared.IsRouteRefused(line))
                {
                    refused.TrySetResult();
                }

                if (link is not null && connected)
                {
                    announced.TrySetResult(link);
                }

                if (shown && lost is false && Cloudflared.IsRegistrationRefused(line))
                {
                    lost = true;
                    cli.Console.StepWarning($"Cloudflare doesn't take the link back: {lastError}. If it no longer opens, run bit share again.");
                }
                else if (lost && Cloudflared.IsConnected(line))
                {
                    lost = false;
                    cli.Console.Step(StepStatus.Succeeded, "The link works again");
                }
            }
        }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var ownHandler = allowedMail.Count > 0 && cli.Http is null ? new HttpClientHandler { AllowAutoRedirect = false } : null;
        Task<ProcessResult>? running = null;
        SignInGate? signInGate = null;

        // Closing the terminal stops the link too: on Windows, cloudflared has a console of its own, which isn't closed with it
        using var hangUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, signal =>
        {
            signal.Cancel = true;
            stop.Cancel();
            running?.ContinueWith(_ => { }, TaskScheduler.Default).Wait(TimeSpan.FromSeconds(4));
        });

        try
        {
            var ready = await steps.RunAsync("share-link", $"Getting a link to {Authority(target)}", async (progress, token) =>
            {
                // The link checks Cloudflare's sign-in itself: cloudflared's --allowed-mail asks for it again seconds after each one
                if (allowedMail.Count > 0)
                {
                    var http = cli.Http ?? ownHandler!;
                    SignInTunnelGrant granted;

                    try
                    {
                        granted = await Cloudflared.RequestSignInTunnelAsync(http, token);
                    }
                    catch (HttpRequestException exp)
                    {
                        return StepResult.Failed("Couldn't get a link", hint: $"{exp.Message.TrimEnd('.')}. {TryAgain}");
                    }

                    signInGate = await SignInGate.StartAsync(target, granted.Hostname, allowedMail, new CloudflareSignIn(http, TimeProvider.System), TimeProvider.System, cli.Log.Write, token);
                    tunnel = Cloudflared.SignInTunnel(cli.Environment, signInGate.Address, granted.Token);

                    lock (gate)
                    {
                        link = $"https://{granted.Hostname}";
                    }
                }

                running = cli.Runner.RunAsync(tunnel with { OnOutputLine = OnLine }, stop.Token);

                using var waited = CancellationTokenSource.CreateLinkedTokenSource(token);
                var first = await Task.WhenAny(announced.Task, refused.Task, running, Task.Delay(LinkWait, waited.Token));
                await waited.CancelAsync();
                token.ThrowIfCancellationRequested();

                if (first == announced.Task)
                {
                    progress("waiting for its name to resolve");

                    return await ResolvesAsync(cli, new Uri(announced.Task.Result).Host, token)
                        ? StepResult.Succeeded("Got a link", Authority(target))
                        : StepResult.Succeeded("Got a link", Authority(target), hint: $"Its name didn't resolve in {ResolveWait.TotalSeconds:0} seconds, so it may take a little longer to open.");
                }

                if (first == running && (await running) is { NotFound: true })
                    return StepResult.Failed("Couldn't get a link", $"{tunnel.FileName} didn't start", hint: $"Delete {Path.GetDirectoryName(tunnel.FileName)}, and bit share downloads it again.");

                lock (gate)
                {
                    if (first == refused.Task)
                        return StepResult.Failed($"Couldn't point {hostname} at the link", "its DNS record wasn't added", hint: $"It has to be a name on the domain you picked at Cloudflare's sign-in, without a DNS record of its own: pick another name, delete that record in Cloudflare, or delete {Cloudflared.AccountKeyPath(cli.Environment)} to sign in for another domain. cloudflared said: {lastError}") with { Attempt = Shown(tunnel) };

                    var why = first == running ? $"cloudflared exited with {running.Result.ExitCode}" : $"none came in {LinkWait.TotalSeconds:0} seconds";
                    var said = lastError is null ? "" : $"cloudflared said: {lastError}. ";
                    return StepResult.Failed("Couldn't get a link", why, hint: said + TryAgain) with { Attempt = Shown(tunnel) };
                }
            }, stop.Token);

            if (ready.Status is not StepStatus.Succeeded)
                return CliApp.ExitFailed;

            var local = Authority(target) + PathOf(target);
            var shared = announced.Task.Result + PathOf(target);

            var who = allowedMail.Count > 0 ? $"{string.Join(", ", allowedMail)}, each after a code Cloudflare emails them," : "anyone who has it";
            var limits = hostname is null && allowedMail.Count == 0 ? " --allowed-mail limits it to the email addresses you name." : "";
            var next = hostname is null ? "the next bit share gets another link" : $"bit share with --hostname {hostname} brings the same link back";

            lock (gate)
            {
                // The link is written as it is, never wrapped, so it can be copied, and read by an agent, in one piece
                cli.Console.Out.WriteLine();
                cli.Console.UnwrappedLine($"  Link  {shared}");
                cli.Console.Out.WriteLine();
                cli.Console.Text($"  It opens everything at {Authority(target)} to {who} while this runs.{limits}");
                cli.Console.Dim($"  Ctrl+C stops it, and {next}.");
                cli.Console.Out.WriteLine();

                if (TerminalQrCode.CanDraw(cli))
                {
                    foreach (var line in TerminalQrCode.Markup(shared))
                    {
                        cli.Console.Out.MarkupLine("  " + line);
                    }

                    cli.Console.Dim("  Point a phone's camera at it to open the link there.");
                    cli.Console.Out.WriteLine();
                }

                cli.Console.Title.Settle($"Sharing {local}");
                shown = true;
            }

            try
            {
                var ended = await running!;

                lock (gate)
                {
                    cli.Console.Fail($"The link stopped working: {lastError ?? $"cloudflared exited with {ended.ExitCode}"}. Run bit share again.");
                }

                return CliApp.ExitFailed;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                cli.Console.Dim($"Stopped {shared}.");
                return CliApp.ExitOk;
            }
        }
        finally
        {
            await stop.CancelAsync();

            if (running is not null)
            {
                await StoppedAsync(running);
            }

            if (signInGate is not null)
            {
                await signInGate.DisposeAsync();
            }
        }
    }

    // What bit ran, without the token a link whose visitors sign in runs with
    private static string Shown(ProcessSpec tunnel) => (tunnel with { Environment = null }).Attempt;

    /// <summary>
    /// The address a port or an address the user gave stands for: a port, with or without a path after it, is on localhost
    /// over http, and an address without a scheme is http.
    /// </summary>
    internal static Uri? Target(string address)
    {
        var text = address.Trim();
        var slash = text.IndexOf('/');
        var portText = slash < 0 ? text : text[..slash];

        if (portText.Length > 0 && portText.All(char.IsAsciiDigit))
            return int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and <= 65535 ? new Uri($"http://localhost:{port}{(slash < 0 ? "/" : text[slash..])}") : null;

        if (text.Contains("://", StringComparison.Ordinal) is false)
        {
            text = "http://" + text;
        }

        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && uri.Host.Length > 0 ? uri : null;
    }

    /// <summary>
    /// The download's progress as lines of their own, for output that isn't a terminal and so shows no spinner, such as an AI agent's:
    /// what it downloads and its size first, then each quarter of it, so a slow download doesn't look like a hang.
    /// </summary>
    private static Action<DownloadProgress> DownloadLines(CliServices cli, string downloading)
    {
        var shown = -1;

        return received =>
        {
            // Without a size from the server, every 10 MB instead
            var step = received.Percent is { } percent ? percent / 25 : (int)(received.ReceivedMegabytes / 10);

            if (shown < 0)
            {
                shown = step;
                cli.Console.Dim(received.TotalMegabytes is { } total ? $"  {downloading}: {total} MB" : $"  {downloading}");
            }
            else if (step > shown)
            {
                shown = step;
                cli.Console.Dim($"    {received}");
            }
        };
    }

    // cloudflared's sign-in prints the address to open, for a browser it couldn't open itself, and where it saved the key
    private static void ShowLoginLine(CliServices cli, string line)
    {
        if (string.IsNullOrWhiteSpace(line) is false)
        {
            cli.Console.UnwrappedLine("    " + line.Trim());
        }
    }

    private static string Authority(Uri target) => target.GetLeftPart(UriPartial.Authority);

    private static string PathOf(Uri target) => target.PathAndQuery is "/" && target.Fragment.Length == 0 ? "" : target.PathAndQuery + target.Fragment;

    private static async Task<bool> AnswersAsync(Uri target, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(target.Host, target.Port, timeout.Token);
            return true;
        }
        catch (Exception exp) when (exp is SocketException || (exp is OperationCanceledException && cancellationToken.IsCancellationRequested is false))
        {
            return false;
        }
    }

    /// <summary>
    /// Whether the link's name resolves, retried each second for a while: cloudflared announces a new quick tunnel's name a few seconds
    /// before DNS has it, and whoever opens the link first would get an error page meanwhile.
    /// </summary>
    private static async Task<bool> ResolvesAsync(CliServices cli, string host, CancellationToken cancellationToken)
    {
        var waiting = System.Diagnostics.Stopwatch.StartNew();
        TimeSpan AtMost(TimeSpan span) => ResolveWait - waiting.Elapsed is var left && left < span ? left : span;

        // The pause can end past the deadline, so each attempt checks it again
        while (AtMost(TimeSpan.FromSeconds(5)) is { Ticks: > 0 } limit)
        {
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            attempt.CancelAfter(limit);

            try
            {
                if (await cli.ResolvesHost(host, attempt.Token))
                    return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
            {
            }

            if (AtMost(TimeSpan.FromSeconds(1)) is not { Ticks: > 0 } pause)
                return false;

            await Task.Delay(pause, cancellationToken);
        }

        return false;
    }

    private static async Task StoppedAsync(Task<ProcessResult> running)
    {
        try
        {
            await running;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exp) when (exp is IOException or InvalidOperationException)
        {
        }
    }

    [GeneratedRegex(@"^(?=.{4,253}$)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]([a-z0-9-]{0,61}[a-z0-9])?$")]
    private static partial Regex HostnameRegex();

    [GeneratedRegex(@"^(\*|[^@\s,*]+)@[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+$")]
    private static partial Regex AllowedMailRegex();
}
