using System.CommandLine;
using System.CommandLine.Invocation;
using System.Runtime.InteropServices;
using System.Text;
using Bit.Cli.Commands;
using Bit.Cli.Infrastructure;
using Bit.Cli.Telemetry;
using Spectre.Console;

namespace Bit.Cli;

public static class CliApp
{
    public const int ExitOk = 0;
    public const int ExitFailed = 1;
    public const int ExitUsage = 2;
    public const int ExitCheckFailed = 3;

    private static readonly string[] longRunningCommands = ["new", "setup", "run", "diff", "translate", "doctor", "clean", "copy", "aot-profile", "migration", "pipeline", "api", "codespace", "check", "outdated", "db", "extension"];

    private static readonly Dictionary<string, string> projectFolders = new() { ["setup"] = "folder-or-repository", ["clean"] = "path", ["rename"] = "path" };

    public static RootCommand BuildRootCommand(Func<CliServices> services)
    {
        var root = new RootCommand("bit CLI: create bit Fabric projects that are ready to run, translate .resx files and decode minified stack traces.")
        {
            NewCommand.Create(services),
            SetupCommand.Create(services),
            RunCommand.Create(services),
            CodespaceCommand.Create(services),
            ShareCommand.Create(services),
            DiffCommand.Create(services),
            DoctorCommand.Create(services),
            TrustCommand.Create(services),
            CleanCommand.Create(services),
            RenameCommand.Create(services),
            CopyCommand.Create(services),
            RemoveCommand.Create(services),
            WorktreeCommand.Create(services),
            HookCommand.Create(services),
            MigrationCommand.Create(services),
            ApiCommand.Create(services),
            CheckCommand.Create(services),
            DbCommand.Create(services),
            OutdatedCommand.Create(services),
            TranslateCommand.Create(services),
            DecodeCommand.Create(services),
            KeysCommand.Create(services),
            PipelineCommand.Create(services),
            AotProfileCommand.Create(services),
            ExtensionCommand.Create(services),
            TelemetryCommand.Create(services),
            UpdateCommand.Create(services),
            LicenseCommand.Create(services),
            AboutCommand.Create(services),
            AdminHelperCommand.Create(services)
        };

        root.Options.OfType<VersionOption>().Single().Action = new PrintVersion();

        return root;
    }

    private sealed class PrintVersion : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            parseResult.InvocationConfiguration.Output.WriteLine(BuildInfo.Version);
            return ExitOk;
        }
    }

    /// <summary>Reads the command line: none asks for the help, and an argument may start with an @, such as bit share's @contoso.com.</summary>
    public static ParseResult Parse(RootCommand root, string[] args) => root.Parse(args.Length is 0 ? ["--help"] : args, new ParserConfiguration { ResponseFileTokenReplacer = null });

    public static async Task<int> InvokeAsync(RootCommand root, ParseResult parseResult, CliServices services, string[] args, InvocationConfiguration configuration, CancellationToken cancellationToken = default)
    {
        services.Arguments = args;

        if (ProjectFolder(root, parseResult, services, args) is { } folder
            && await services.SelfUpdate.HandOffToProjectBitAsync(folder, args, cancellationToken, CommandPath(parseResult.CommandResult, root).FirstOrDefault()) is { } exitCode)
            return exitCode;

        if (parseResult.Errors is [var error, ..] && AsksAboutBit(parseResult, args) is false && parseResult.CommandResult.Command.Subcommands.Count == 0)
            return services.UsageError("command-line", error.Message);

        if (LicensedFolder(root, parseResult, services, args) is { } licensed
            && await new Licensing.LicenseCheck(services).BeforeCommandAsync(licensed, cancellationToken) is false)
        {
            services.Telemetry.SetTag(TelemetryFields.UsageError, "no-license");
            services.Console.Fail("The command didn't run, as the project needs its license first.");
            return ExitFailed;
        }

        var misused = parseResult.Errors.Count > 0 && AsksAboutBit(parseResult, args) is false;

        if (misused && parseResult.UnmatchedTokens is [var typed, ..])
            return services.UsageError("command-line", NoSuchCommand(parseResult, root, typed));

        // What's left of a misuse is a command that lacks its own, such as bit keys, and the help lists them.
        var commandExitCode = await parseResult.InvokeAsync(configuration);

        return misused ? ExitUsage : commandExitCode;
    }

    private static string NoSuchCommand(ParseResult parseResult, RootCommand root, string typed)
    {
        var command = parseResult.CommandResult.Command;
        var path = string.Join(' ', CommandPath(parseResult.CommandResult, root).Prepend("bit"));

        var closest = command.Subcommands.Where(c => c.Hidden is false).Select(c => c.Name).Concat(command.Options.Select(o => o.Name))
            .Select(name => (Name: name, Distance: Distance(name.TrimStart('-'), typed.TrimStart('-'))))
            .Where(n => n.Distance <= 2 && n.Distance < typed.Length)
            .OrderBy(n => n.Distance)
            .FirstOrDefault().Name;

        return $"There's no {path} {typed}.{(closest is null ? "" : $" Did you mean {path} {closest}?")} {path} --help lists what there is.";
    }

    /// <summary>How many letters to add, drop or change to get from one word to the other.</summary>
    private static int Distance(string from, string to)
    {
        var row = Enumerable.Range(0, to.Length + 1).ToArray();

        for (var i = 1; i <= from.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;

            for (var j = 1; j <= to.Length; j++)
            {
                (diagonal, row[j]) = (row[j], Math.Min(Math.Min(row[j], row[j - 1]) + 1, diagonal + (from[i - 1] == to[j - 1] ? 0 : 1)));
            }
        }

        return row[^1];
    }

    /// <summary>The project folder whose license is checked before the command; null for a command that works on no project.</summary>
    private static string? LicensedFolder(RootCommand root, ParseResult parseResult, CliServices services, string[] args)
    {
        if (parseResult.Errors.Count > 0 || CommandPath(parseResult.CommandResult, root).FirstOrDefault() is not { } command || Licensing.LicenseCheck.CommandsWithoutACheck.Contains(command))
            return null;

        return ProjectFolder(root, parseResult, services, args);
    }

    private static string? ProjectFolder(RootCommand root, ParseResult parseResult, CliServices services, string[] args)
    {
        if (AsksAboutBit(parseResult, args))
            return null;

        var current = services.Environment.CurrentDirectory;
        var command = CommandPath(parseResult.CommandResult, root).FirstOrDefault();
        var unread = parseResult.Errors.Count > 0;

        if (command is null)
            return unread ? current : null;

        if (SelfUpdate.CommandsWithoutAProject.Contains(command) || (command is "setup" && unread is false))
            return null;

        try
        {
            var symbol = projectFolders.GetValueOrDefault(command) ?? parseResult.CommandResult.Command.Options.FirstOrDefault(o => o.Name is ProjectOptions.ProjectName)?.Name;

            if (symbol is null || parseResult.GetValue<string?>(symbol) is not { Length: > 0 } folder)
                return current;

            var given = Path.GetFullPath(folder, current);

            return command is "setup" && Directory.Exists(given) is false ? null : given;
        }
        catch (Exception exp) when (exp is InvalidOperationException or ArgumentException or NotSupportedException)
        {
            return command is "setup" ? null : current;
        }
    }

    /// <summary>Whether a command line only asks for bit's help or version: no run to log or report, which a mistyped one is.</summary>
    public static bool AsksAboutBit(ParseResult parseResult, string[] args) => args.Length is 0 || args.Any(a => a is "--help" or "-h" or "-?" or "/?")
        || (args.Contains("--version") && (parseResult.CommandResult.Command is RootCommand || parseResult.CommandResult.Command.Options.Any(o => o.Name is "--version") is false));

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            Console.OutputEncoding = new UTF8Encoding(false);
        }
        catch (Exception exp) when (exp is IOException or PlatformNotSupportedException)
        {
        }

        CliEnvironment environment;

        try
        {
            environment = CliEnvironment.FromProcess();
        }
        catch (IOException)
        {
            Console.Error.WriteLine("The folder this terminal is in isn't there anymore. Go to another one, then run bit again.");
            return ExitFailed;
        }

        Environment.SetEnvironmentVariable(SelfUpdate.HandedOffVariable, null);
        var console = CliConsole.Create();
        CliServices? services = null;

        var root = BuildRootCommand(() => services!);
        var parseResult = Parse(root, args);
        var commandPath = CommandPath(parseResult.CommandResult, root);
        var commandName = commandPath.Count == 0 ? "bit" : string.Join('-', commandPath);
        var topCommandName = commandPath.Count == 0 ? "bit" : commandPath[0];

        // A git hook runs on every commit and push, and an AI agent asks for the help often, so neither keeps a log, which would push the other commands' logs out
        var isHook = topCommandName is HookCommand.Name;
        var asksAboutBit = AsksAboutBit(parseResult, args);
        using var log = new CliLog(isHook || asksAboutBit ? null : environment.LogsDirectory, commandName);
        services = new CliServices(environment, console, log: log);
        log.Write($"bit {BuildInfo.Version} ({BuildInfo.Commit ?? "local build"}) on {environment.Os} {environment.Architecture}: {string.Join(' ', args.Select(ProcessSpec.Quote))}");

        var isMeta = commandName is Tools.AdministratorSession.CommandName || isHook || asksAboutBit;
        // A project's own setting applies to every command that works in it, or on it.
        var folder = isMeta && isHook is false ? null : ProjectFolder(root, parseResult, services, args) ?? environment.CurrentDirectory;
        var decision = TelemetryDecision.Resolve(environment, services.Settings, BuildInfo.CanSendTelemetry, folder);

        // A hook sends only a failed run's error report, so a commit that goes through never waits on bit's telemetry.
        if (isHook)
        {
            decision = decision with { Level = TelemetryLevel.Errors };
        }

        // The pages bit serves to its VS Code extension aren't a run anyone reads: their notice would be marked seen unseen.
        if (isMeta is false && commandName is not "telemetry" && topCommandName is not ExtensionCommand.Name && TelemetryNotice.ShouldShow(decision, services.Settings))
        {
            TelemetryNotice.Show(commandName is "decode" ? console.Error : console.Out, services.Settings);
        }

        services.Telemetry = isMeta && isHook is false
            ? CliTelemetry.Disabled(decision)
            : CliTelemetry.Start(decision, environment, services.Settings, commandName, longRunningCommands.Contains(topCommandName), Console.Error);

        if (folder is not null)
        {
            services.Telemetry.SetProject(folder);
        }

        if (services.Settings.IsFirstRun)
        {
            services.Settings.Save();
        }

        using var title = new ConsoleTitle(isMeta is false && console.IsInteractive && Console.IsOutputRedirected is false && environment.IsCI is false, console.Unicode, $"bit {string.Join(' ', commandPath)}");
        console.Title = title;

        // The command has its own; this is for what comes before it: getting another bit, and the wait for a license
        using var stopping = new CancellationTokenSource();
        using var ctrlC = PosixSignalRegistration.Create(PosixSignal.SIGINT, signal =>
        {
            // Pressed again, it ends bit at once, unless the command sees to it itself
            if (stopping.IsCancellationRequested is false)
            {
                signal.Cancel = true;
                stopping.Cancel();
            }
        });

        var exitCode = ExitFailed;

        try
        {
            exitCode = await InvokeAsync(root, parseResult, services, args, new InvocationConfiguration { EnableDefaultExceptionHandler = false, ProcessTerminationTimeout = TimeSpan.FromSeconds(10) }, stopping.Token);
            return exitCode;
        }
        catch (OperationCanceledException)
        {
            console.Fail("Canceled.");
            return exitCode = 130;
        }
        catch (Exception exp)
        {
            services.Telemetry.RecordException(null, exp);
            log.Write(exp.ToString());

            console.Fail($"Something went wrong inside bit: {exp.Message}");
            if (log.FilePath is not null)
            {
                console.Error.MarkupLine($"  [grey]Log[/]       {Markup.Escape(log.FilePath)}");
            }

            if (services.Telemetry.ErrorId is { } errorId)
            {
                console.Error.MarkupLine($"  [grey]Error ID[/]  {errorId}  [grey]quote it in an issue: {BuildInfo.RepositoryUrl}/issues/new[/]");
            }

            return exitCode = ExitFailed;
        }
        finally
        {
            await Projects.AdministratorNeeds.EndAsync(services);
            await services.Telemetry.CompleteAsync(exitCode);
        }
    }

    public static IReadOnlyList<string> CommandPath(System.CommandLine.Parsing.CommandResult result, Command root)
    {
        var names = new List<string>();

        for (var current = result; current is not null && current.Command != root; current = current.Parent as System.CommandLine.Parsing.CommandResult)
        {
            names.Insert(0, current.Command.Name);
        }

        return names;
    }
}
