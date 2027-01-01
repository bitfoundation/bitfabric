using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Bit.Cli.Infrastructure;

public sealed record ProcessSpec
{
    public required string FileName { get; init; }

    public IReadOnlyList<string> Arguments { get; init; } = [];

    public string? WorkingDirectory { get; init; }

    public IReadOnlyDictionary<string, string?>? Environment { get; init; }

    public bool Interactive { get; init; }

    public bool TakesOver { get; init; }

    public TimeSpan? Timeout { get; init; }

    public Action<string>? OnOutputLine { get; init; }

    /// <summary>Takes the lines of standard error apart from <see cref="OnOutputLine"/>, which otherwise gets both, in no set order.</summary>
    public Action<string>? OnErrorLine { get; init; }

    public string? StandardInput { get; init; }

    /// <summary>Ends the process when bit ends, even when bit is stopped by its process id, such as a public link that mustn't outlive bit share.</summary>
    public bool EndsWithBit { get; init; }

    /// <summary>
    /// Leaves the command, what it writes and its exit out of bit's log, for one that runs every few seconds or writes whole
    /// files, such as the extension reading the project's branches with git. A timeout is still logged; the caller logs a failure.
    /// </summary>
    public bool Quiet { get; init; }

    public string CommandLine => string.Join(' ', new[] { FileName }.Concat(Arguments).Select(Quote));

    public string Attempt
    {
        get
        {
            var variables = (Environment ?? new Dictionary<string, string?>())
                .Where(v => v.Value is not null && v.Key is not ("DOTNET_NOLOGO" or "MSBUILDTERMINALLOGGER" or "DOTNET_CLI_UI_LANGUAGE") && v.Key.StartsWith("GIT_CONFIG_", StringComparison.Ordinal) is false)
                .Select(v => $"{v.Key}={v.Value}")
                .ToList();

            var where = WorkingDirectory is null ? "" : $" in {WorkingDirectory}";
            var with = variables.Count == 0 ? "" : $", with {string.Join(", ", variables)}";
            var input = StandardInput is null ? "" : ", answering its prompts on standard input";

            return $"bit ran this{where}{with}{input}: {CommandLine}";
        }
    }

    public string ShellCommandLine(HostOs os)
    {
        var line = string.Join(' ', new[] { FileName }.Concat(Arguments).Select(a => ShellQuote(a, os)));
        return os is HostOs.Windows && line[0] is '"' or '\'' ? "& " + line : line;
    }

    public ProcessSpec WithSudo(CliServices cli)
    {
        string[] proxy = cli.Environment.ProxyVariables is { Count: > 0 } variables ? [$"--preserve-env={string.Join(',', variables)}"] : [];

        return this with { FileName = "sudo", Arguments = ["-n", .. proxy, cli.Runner.FindExecutable(FileName) ?? FileName, .. Arguments], Timeout = null };
    }

    /// <summary>Commands to run in a folder, one a line: Windows PowerShell can't read &amp;&amp;.</summary>
    public static string CommandsIn(string directory, HostOs os, params string[] commands) => string.Join('\n', [$"cd {ShellQuote(directory, os)}", .. commands]);

    public static string DotnetIn(string directory, HostOs os, IEnumerable<string> arguments) => CommandsIn(directory, os, $"dotnet {string.Join(' ', arguments.Select(Quote))}");

    public static string Quote(string value)
    {
        if (IsPlain(value))
            return value;

        return $"\"{value.Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
    }

    public static string ShellQuote(string value, HostOs os) => os switch
    {
        HostOs.Windows when value.IndexOfAny(['$', '`', '"', ',', '@']) < 0 => Quote(value),
        HostOs.Windows => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'",
        _ when IsPlain(value) && value.Contains('\\') is false => value,
        _ => $"'{value.Replace("'", "'\\''", StringComparison.Ordinal)}'"
    };

    private static bool IsPlain(string value) => value.Length > 0 && value.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' or '/' or '\\' or ':' or '=' or ',' or '@' or '+');
}

public sealed record ProcessResult
{
    public required int ExitCode { get; init; }

    /// <summary>What it wrote, its errors included; only its answer after a git command that succeeded, as git writes its warnings beside it.</summary>
    public string Output { get; init; } = "";

    public TimeSpan Duration { get; init; }

    public bool NotFound { get; init; }

    public bool TimedOut { get; init; }

    public ProcessSpec? Spec { get; init; }

    public bool Succeeded => ExitCode == 0 && NotFound is false && TimedOut is false;

    public IEnumerable<string> OutputLines => Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r'));
}

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(ProcessSpec spec, CancellationToken cancellationToken = default);

    /// <summary>Starts a program that goes on after bit, without bit's own output: a pipe or an AI agent that reads it waits until nobody holds it.</summary>
    bool StartDetached(ProcessSpec spec);

    string? FindExecutable(string name);
}

public sealed class ProcessRunner(CliEnvironment environment, CliLog log) : IProcessRunner
{
    /// <summary>What's kept of a longer output's start, and again of its end, where a command writes its result and its errors.</summary>
    private const int MaxCapturedCharacters = 512 * 1024;

    public string? FindExecutable(string name) => FindExecutable(name, environment.GetVariable("PATH"));

    /// <summary>A command that brings a <c>PATH</c> of its own is looked for on that one.</summary>
    private string? FindExecutable(ProcessSpec spec) => FindExecutable(spec.FileName, spec.Environment?.GetValueOrDefault("PATH") ?? environment.GetVariable("PATH"));

    private string? FindExecutable(string name, string? path)
    {
        if (Path.IsPathRooted(name))
            return File.Exists(name) && IsAppleStandIn(name) is false ? name : null;

        var extensions = environment.IsWindows
            ? (environment.GetVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries).Prepend("")
            : [""];

        var directories = (path ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        foreach (var directory in directories)
        {
            foreach (var extension in extensions)
            {
                if (environment.IsWindows && extension.Length == 0 && Path.HasExtension(name) is false)
                    continue;

                try
                {
                    var candidate = Path.Combine(directory.Trim('"'), name + extension);
                    if (File.Exists(candidate) && IsAppleStandIn(candidate) is false)
                        return candidate;
                }
                catch (ArgumentException)
                {
                }
            }
        }

        return null;
    }

    private bool IsAppleStandIn(string executable)
        => environment.IsMacOS && AppleDeveloperTools.IsStandIn(executable, environment.GetVariable("DEVELOPER_DIR"), Directory.Exists);

    public async Task<ProcessResult> RunAsync(ProcessSpec spec, CancellationToken cancellationToken = default)
    {
        return await RunCoreAsync(spec, cancellationToken) with { Spec = spec };
    }

    private async Task<ProcessResult> RunCoreAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        if (spec.Quiet is false)
        {
            log.Write($"> {spec.CommandLine}{(spec.WorkingDirectory is null ? "" : $"   (in {spec.WorkingDirectory})")}");
        }

        // Never left to the system, whose own search isn't the same on every computer
        if (FindExecutable(spec) is not { } executable)
            return NotFound(spec, stopwatch);

        var startInfo = CreateStartInfo(executable, spec);
        startInfo.UseShellExecute = false;
        startInfo.WorkingDirectory = spec.WorkingDirectory ?? environment.CurrentDirectory;
        startInfo.RedirectStandardOutput = spec.Interactive is false;
        startInfo.RedirectStandardError = spec.Interactive is false;
        startInfo.RedirectStandardInput = spec.Interactive is false;
        startInfo.StandardOutputEncoding = spec.Interactive ? null : Encoding.UTF8;
        startInfo.StandardErrorEncoding = spec.Interactive ? null : Encoding.UTF8;
        startInfo.StandardInputEncoding = spec.Interactive ? null : new UTF8Encoding(false);
        startInfo.CreateNoWindow = spec.Interactive is false;

        PrepareStart(startInfo, spec);

        using var process = new Process { StartInfo = startInfo };
        var output = new StringBuilder();
        var outputEnd = new StringBuilder();
        var gitErrors = spec.FileName is "git" ? new StringBuilder() : null;
        var outputLock = new object();

        void OnData(string? line, bool isError)
        {
            if (line is null)
                return;

            lock (outputLock)
            {
                (isError && gitErrors is not null ? gitErrors : output.Length < MaxCapturedCharacters ? output : outputEnd).AppendLine(line);

                if (outputEnd.Length > 2 * MaxCapturedCharacters)
                {
                    outputEnd.Remove(0, outputEnd.Length - MaxCapturedCharacters);
                }
            }

            if (spec.Quiet is false)
            {
                log.Write(line);
            }

            (isError && spec.OnErrorLine is not null ? spec.OnErrorLine : spec.OnOutputLine)?.Invoke(line);
        }

        process.OutputDataReceived += (_, e) => OnData(e.Data, isError: false);
        process.ErrorDataReceived += (_, e) => OnData(e.Data, isError: true);

        try
        {
            if (process.Start() is false)
                return NotFound(spec, stopwatch);
        }
        catch (Win32Exception)
        {
            return NotFound(spec, stopwatch);
        }

        if (spec.EndsWithBit && OperatingSystem.IsWindows() && WindowsJob.Add(process) is false)
        {
            log.Write("  couldn't tie it to bit's own lifetime");
        }

        using var signals = spec.TakesOver ? new SignalsLeftTo(process) : null;

        if (spec.Interactive is false)
        {
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            try
            {
                if (spec.StandardInput is not null)
                {
                    await process.StandardInput.WriteAsync(spec.StandardInput.AsMemory(), cancellationToken);
                }

                process.StandardInput.Close();
            }
            catch (IOException)
            {
            }
        }

        using var timeoutSource = spec.Timeout is { } timeout ? new CancellationTokenSource(timeout) : new CancellationTokenSource();
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        try
        {
            await process.WaitForExitAsync(linkedSource.Token);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);

            if (cancellationToken.IsCancellationRequested)
                throw;

            log.Write($"  timed out after {stopwatch.Elapsed}");
            return new ProcessResult { ExitCode = -1, Output = $"{output}{outputEnd}", Duration = stopwatch.Elapsed, TimedOut = true };
        }

        if (spec.Quiet is false)
        {
            log.Write(string.Create(CultureInfo.InvariantCulture, $"  exited with {process.ExitCode} in {stopwatch.Elapsed.TotalSeconds:0.0}s"));
        }

        lock (outputLock)
        {
            return new ProcessResult { ExitCode = process.ExitCode, Output = $"{output}{outputEnd}{(process.ExitCode is 0 ? null : gitErrors)}", Duration = stopwatch.Elapsed };
        }
    }

    public bool StartDetached(ProcessSpec spec)
    {
        log.Write($"> {spec.CommandLine}   (detached)");

        if (FindExecutable(spec) is not { } executable)
        {
            log.Write($"  {spec.FileName} was not found");
            return false;
        }

        var startInfo = environment.IsWindows
            ? CreateStartInfo(executable, spec)
            : new ProcessStartInfo("/bin/sh", ["-c", "exec \"$0\" \"$@\" </dev/null >/dev/null 2>&1", executable, .. spec.Arguments]);
        startInfo.UseShellExecute = false;
        startInfo.WorkingDirectory = spec.WorkingDirectory ?? environment.CurrentDirectory;
        startInfo.CreateNoWindow = true;

        PrepareStart(startInfo, spec);

        try
        {
            using var output = environment.IsWindows ? new OwnOutput() : null;
            using var process = Process.Start(startInfo);
            return process is not null;
        }
        catch (Win32Exception)
        {
            log.Write($"  {spec.FileName} was not found");
            return false;
        }
    }

    private ProcessStartInfo CreateStartInfo(string executable, ProcessSpec spec)
    {
        if (environment.IsWindows && WindowsShell.IsBatchFile(executable))
            return new ProcessStartInfo(environment.GetVariable("ComSpec") ?? "cmd.exe", WindowsShell.CommandLine(executable, spec.Arguments));

        var startInfo = new ProcessStartInfo(executable);

        foreach (var argument in spec.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    private void PrepareStart(ProcessStartInfo startInfo, ProcessSpec spec)
    {
        if (spec.Environment is not null)
        {
            foreach (var (key, value) in spec.Environment)
            {
                if (value is null)
                {
                    startInfo.Environment.Remove(key);
                }
                else
                {
                    startInfo.Environment[key] = value;
                }
            }
        }
    }

    private ProcessResult NotFound(ProcessSpec spec, Stopwatch stopwatch)
    {
        log.Write($"  {spec.FileName} was not found");
        return new ProcessResult { ExitCode = -1, NotFound = true, Duration = stopwatch.Elapsed };
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (process.HasExited is false)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception exp) when (exp is InvalidOperationException or Win32Exception or NotSupportedException or AggregateException)
        {
        }
    }

    // The terminal sends Ctrl+C to both processes, so this one only waits; SIGTERM comes to this one alone, so it's passed on
    private sealed class SignalsLeftTo : IDisposable
    {
        private const int Terminate = 15;

        private readonly List<PosixSignalRegistration> registrations = [];

        public SignalsLeftTo(Process process)
        {
            try
            {
                registrations.Add(PosixSignalRegistration.Create(PosixSignal.SIGINT, context => context.Cancel = true));
                registrations.Add(PosixSignalRegistration.Create(PosixSignal.SIGQUIT, context => context.Cancel = true));

                if (OperatingSystem.IsWindows() is false)
                {
                    registrations.Add(PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
                    {
                        context.Cancel = true;

                        try
                        {
                            if (process.HasExited is false)
                            {
                                _ = kill(process.Id, Terminate);
                            }
                        }
                        catch (Exception exp) when (exp is InvalidOperationException or Win32Exception or NotSupportedException or EntryPointNotFoundException or DllNotFoundException)
                        {
                        }
                    }));
                }
            }
            catch (Exception exp) when (exp is PlatformNotSupportedException or IOException)
            {
            }
        }

        public void Dispose()
        {
            foreach (var registration in registrations)
            {
                registration.Dispose();
            }
        }

        [DllImport("libc", SetLastError = true)]
        private static extern int kill(int pid, int signal);
    }

    /// <summary>On Windows, keeps bit's input and output from the programs started until it's disposed: they'd get them as their own, or as handles they inherit.</summary>
    private sealed class OwnOutput : IDisposable
    {
        private const int Inherit = 1;

        private readonly List<(int Standard, nint Handle, int Flags)> taken = [];

        public OwnOutput()
        {
            foreach (var standard in (int[])[-10, -11, -12])
            {
                var handle = GetStdHandle(standard);

                if (GetHandleInformation(handle, out var flags))
                {
                    taken.Add((standard, handle, flags));
                    _ = SetHandleInformation(handle, Inherit, 0);
                    _ = SetStdHandle(standard, 0);
                }
            }
        }

        public void Dispose()
        {
            foreach (var (standard, handle, flags) in taken)
            {
                _ = SetStdHandle(standard, handle);
                _ = SetHandleInformation(handle, Inherit, flags);
            }
        }

        [DllImport("kernel32.dll")]
        private static extern nint GetStdHandle(int standard);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetStdHandle(int standard, nint handle);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetHandleInformation(nint handle, out int flags);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetHandleInformation(nint handle, int mask, int flags);
    }
}
