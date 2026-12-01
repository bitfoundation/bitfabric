using System.CommandLine;
using System.Globalization;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Bit.Cli.Infrastructure;
using Bit.Cli.Tools;
using Spectre.Console;

namespace Bit.Cli.Commands;

/// <summary>
/// bit share: a public https link to an address on this device, such as the app, the Workbench or the landing page, for a
/// phone, a tablet or a teammate. The name and the help say what it does rather than what carries it, which today is a
/// cloudflared quick tunnel (TryCloudflare).
/// </summary>
public static class ShareCommand
{
    private static readonly TimeSpan LinkWait = TimeSpan.FromMinutes(1);

    public static Command Create(Func<CliServices> services)
    {
        var addressArgument = new Argument<string>("port-or-address") { Description = "A port on this device, such as 5000 or 5000/boards, or an address on it, such as https://localhost:5001/boards. A path is kept in the link." };

        var command = new Command("share", "Give a port or address on this device a public https link that opens on any other device, such as a phone or a teammate's computer, and keep it open until Ctrl+C. Anyone who has the link can open it.")
        {
            addressArgument
        };

        command.SetAction((parseResult, cancellationToken) => RunAsync(services(), parseResult.GetValue(addressArgument)!, cancellationToken));

        return command;
    }

    internal static async Task<int> RunAsync(CliServices cli, string address, CancellationToken cancellationToken)
    {
        if (Target(address) is not { } target)
            return cli.UsageError("address-invalid", $"'{address}' is neither a port nor an http or https address. Pass the port the app listens on, such as 5000, or its address, such as https://localhost:5001.");

        var steps = new StepRunner(cli);

        if (File.Exists(Cloudflared.ExecutablePath(cli.Environment)) is false || File.Exists(Cloudflared.ConfigPath(cli.Environment)) is false)
        {
            if (Cloudflared.ReleaseFile(cli.Environment) is null)
                return cli.UsageError("share-unsupported", $"bit share has nothing to run on {cli.Environment.Os} on {cli.Environment.Architecture}.");

            var got = await steps.RunAsync("share-download", $"Downloading cloudflared {Cloudflared.Version}, which makes the link", async (_, token) =>
            {
                using var handler = new HttpClientHandler();
                var executable = await Cloudflared.EnsureAsync(cli.Environment, handler, token);
                return StepResult.Succeeded($"Downloaded cloudflared {Cloudflared.Version}", Path.GetDirectoryName(executable));
            }, cancellationToken);

            if (got.Status is StepStatus.Failed)
                return CliApp.ExitFailed;
        }

        if (await AnswersAsync(target, cancellationToken) is false)
        {
            cli.Console.StepWarning($"Nothing answers at {Authority(target)} yet, so the link shows an error page until something does.");
        }

        var tunnel = Cloudflared.QuickTunnel(cli.Environment, target);
        var announced = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new object();
        string? link = null;
        string? lastError = null;
        var connected = false;

        void OnLine(string line)
        {
            lock (gate)
            {
                link ??= Cloudflared.LinkIn(line);
                connected |= Cloudflared.IsConnected(line);
                lastError = Cloudflared.ErrorIn(line) ?? lastError;

                if (link is not null && connected)
                {
                    announced.TrySetResult(link);
                }
            }
        }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var running = cli.Runner.RunAsync(tunnel with { OnOutputLine = OnLine }, stop.Token);

        // Closing the terminal stops the link too: on Windows, cloudflared has a console of its own, which isn't closed with it
        using var hangUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, signal =>
        {
            signal.Cancel = true;
            stop.Cancel();
            running.ContinueWith(_ => { }, TaskScheduler.Default).Wait(TimeSpan.FromSeconds(4));
        });

        try
        {
            var ready = await steps.RunAsync("share-link", $"Getting a link to {Authority(target)}", async (_, token) =>
            {
                using var waited = CancellationTokenSource.CreateLinkedTokenSource(token);
                var first = await Task.WhenAny(announced.Task, running, Task.Delay(LinkWait, waited.Token));
                await waited.CancelAsync();
                token.ThrowIfCancellationRequested();

                if (first == announced.Task)
                    return StepResult.Succeeded("Got a link", Authority(target));

                if (first == running && (await running) is { NotFound: true })
                    return StepResult.Failed("Couldn't get a link", $"{tunnel.FileName} didn't start", hint: $"Delete {Path.GetDirectoryName(tunnel.FileName)}, and bit share downloads it again.");

                lock (gate)
                {
                    var why = first == running ? $"cloudflared exited with {running.Result.ExitCode}" : $"none came in {LinkWait.TotalSeconds:0} seconds";
                    var said = lastError is null ? "" : $"cloudflared said: {lastError}. ";
                    return StepResult.Failed("Couldn't get a link", why, hint: $"{said}Check that this device is online, then run bit share again.") with { Attempt = tunnel.Attempt };
                }
            }, cancellationToken);

            if (ready.Status is not StepStatus.Succeeded)
                return CliApp.ExitFailed;

            var local = Authority(target) + PathOf(target);
            var shared = announced.Task.Result + PathOf(target);

            // The link is written as it is, never wrapped, so it can be copied, and read by an agent, in one piece
            cli.Console.Out.WriteLine();
            cli.Console.UnwrappedLine($"  Link  {shared}");
            cli.Console.Out.MarkupLine($"  [grey]It opens {Markup.Escape(local)} on any device, for anyone who has it, while this runs. Ctrl+C stops it, and the next bit share gets another link.[/]");
            cli.Console.Out.WriteLine();
            cli.Console.Title.Settle($"Sharing {local}");

            try
            {
                var ended = await running;

                lock (gate)
                {
                    cli.Console.Fail($"The link stopped working: {lastError ?? $"cloudflared exited with {ended.ExitCode}"}. Run bit share again for a new one.");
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
            await StoppedAsync(running);
        }
    }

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
}
