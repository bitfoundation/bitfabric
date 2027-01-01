using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Telemetry;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class TelemetryCommand
{
    private static readonly string[] levels = ["off", "errors", "all", "default"];

    public static Command Create(Func<CliServices> services)
    {
        var levelArgument = new Argument<string?>("level")
        {
            Description = "off or errors (only a failed run's error report, which always goes), all (the default: everything, the options you pick included), or default to drop the setting and follow the one above it.",
            Arity = ArgumentArity.ZeroOrOne
        };
        levelArgument.AcceptOnlyFromAmong(levels);

        var projectOption = new Option<string?>(ProjectOptions.ProjectName)
        {
            Description = "For one project only: the one this folder, or the folder given, belongs to. Every clone and worktree of it shares the setting, which stays in your ~/.bitplatform, not in the project.",
            HelpName = "folder",
            Arity = ArgumentArity.ZeroOrOne
        };

        var command = new Command("telemetry", "Show what bit reports to the bit platform team, and change it, for you or for one project.")
        {
            levelArgument,
            projectOption
        };

        command.SetAction(parseResult =>
        {
            var cli = services();
            var level = parseResult.GetValue(levelArgument);
            var forProject = parseResult.GetResult(projectOption) is not null;
            var given = parseResult.GetValue(projectOption);

            // bit telemetry --project off: the option took the level as its folder.
            if (forProject && level is null && given is not null && levels.Contains(given) && Directory.Exists(Path.GetFullPath(given, cli.Environment.CurrentDirectory)) is false)
            {
                level = given;
                given = null;
            }

            var folder = Path.GetFullPath(given ?? ".", cli.Environment.CurrentDirectory);
            var project = Directory.Exists(folder) ? ProjectKey.Find(folder) : null;

            if (forProject && project is null)
                return cli.UsageError("no-project", $"{folder} is in no bit project and no git repository, so there's no project to set it for.");

            if (level is not null)
            {
                var value = level is "default" ? null : level;

                if (forProject)
                {
                    var projects = ProjectSettings.Load(cli.Environment);
                    projects.SetTelemetry(project!, value);

                    if (projects.Save() is false)
                    {
                        cli.Console.Fail(NotSaved(ProjectSettings.PathOf(cli.Environment), projects.IsUnread));
                        return CliApp.ExitFailed;
                    }
                }
                else
                {
                    cli.Settings.Telemetry = value;

                    if (cli.Settings.Save() is false)
                    {
                        cli.Console.Fail(NotSaved(CliSettings.PathOf(cli.Environment), cli.Settings.IsUnread));
                        return CliApp.ExitFailed;
                    }
                }
            }

            var decision = TelemetryDecision.Resolve(cli.Environment, cli.Settings, BuildInfo.CanSendTelemetry, folder);
            var name = decision.Level is TelemetryLevel.Errors ? "off, apart from error reports" : "on";

            if (level is not null && decision.Level is TelemetryLevel.Errors)
            {
                cli.Telemetry.SendErrorsOnly();
            }

            cli.Console.Out.MarkupLine($"Telemetry is [bold]{name}[/] [grey](set by {Markup.Escape(decision.Reason)})[/]");
            cli.Console.Out.MarkupLine(decision.Level switch
            {
                TelemetryLevel.Errors => "[grey]Sent: only a failed run's error report: which step failed, error codes, crash types and stack traces, OS and versions, with a random id for this computer and the project's id. Never names, paths or file contents.[/]",
                _ => "[grey]Sent: the error reports, how often each step runs and how long it takes, and the template options, platforms and tools you pick, and translation volumes, with a random id for this computer and the project's id.[/]"
            });

            if (decision.Reason is TelemetryDecision.ProjectReason && project is not null)
            {
                cli.Console.Out.MarkupLine($"[grey]That's {Markup.Escape(project.Name)}'s own setting, in every clone and worktree of it.[/] bit telemetry default --project [grey]drops it.[/]");
            }

            if (decision.Reports is false)
            {
                cli.Console.Out.MarkupLine("[grey]This build has no telemetry endpoint, so it sends nothing anyway.[/]");
            }

            if (level is not null and not "default" && TelemetryDecision.ParseLevel(level) != decision.Level)
            {
                cli.Console.Warn($"{decision.Reason} overrides the setting you just saved.");
            }

            cli.Console.Out.MarkupLine($"[grey]Change it with[/] bit telemetry off|errors|all[grey], add[/] --project [grey]for this project only, or set BIT_CLI_TELEMETRY. DO_NOT_TRACK=1 leaves only the error reports too. Details: {Markup.Escape(TelemetryNotice.DocsUrl)}[/]");
            return CliApp.ExitOk;
        });

        return command;
    }

    private static string NotSaved(string file, bool unread) => unread
        ? $"Couldn't read {file}, so it stays as it is. Correct it or delete it, then run this again."
        : $"Couldn't write {file}.";
}
