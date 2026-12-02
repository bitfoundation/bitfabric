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
            Description = "off, errors (the default: error reports only), all (error reports plus the options you pick), or default to drop the setting and follow the one above it.",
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
                        cli.Console.Fail($"Couldn't write {ProjectSettings.PathOf(cli.Environment)}.");
                        return CliApp.ExitFailed;
                    }
                }
                else
                {
                    cli.Settings.Telemetry = value;

                    if (cli.Settings.Save() is false)
                    {
                        cli.Console.Fail($"Couldn't write {Path.Combine(cli.Environment.BitDirectory, "settings.json")}.");
                        return CliApp.ExitFailed;
                    }
                }
            }

            var decision = TelemetryDecision.Resolve(cli.Environment, cli.Settings, BuildInfo.CanSendTelemetry, folder);
            var name = TelemetryDecision.Name(decision.Level);

            // Turning it off sends nothing, not even this run.
            if (level is not null && decision.Level is TelemetryLevel.Off)
            {
                cli.Telemetry.Mute();
            }

            cli.Console.Out.MarkupLine($"Telemetry is [bold]{name}[/] [grey](set by {Markup.Escape(decision.Reason)})[/]");
            cli.Console.Out.MarkupLine(decision.Level switch
            {
                TelemetryLevel.Off => "[grey]Nothing is sent.[/]",
                TelemetryLevel.Errors => "[grey]Sent: whether each step worked, error codes, crash types and stack traces, OS and versions. Never names, paths or file contents.[/]",
                _ => "[grey]Sent: the error reports, plus the template options, platforms and tools you pick, and translation volumes.[/]"
            });

            if (decision.Reason is TelemetryDecision.ProjectReason && project is not null)
            {
                cli.Console.Out.MarkupLine($"[grey]That's {Markup.Escape(project.Name)}'s own setting, in every clone and worktree of it.[/] bit telemetry default --project [grey]drops it.[/]");
            }

            if (decision.CanSend is false && decision.Level is not TelemetryLevel.Off)
            {
                cli.Console.Out.MarkupLine("[grey]This build has no telemetry endpoint, so it sends nothing anyway.[/]");
            }

            if (level is not null and not "default" && TelemetryDecision.ParseLevel(level) != decision.Level)
            {
                cli.Console.Warn($"{decision.Reason} overrides the setting you just saved.");
            }

            cli.Console.Out.MarkupLine($"[grey]Change it with[/] bit telemetry off|errors|all[grey], add[/] --project [grey]for this project only, or set BIT_CLI_TELEMETRY. DO_NOT_TRACK=1 turns everything off. Details: {Markup.Escape(TelemetryNotice.DocsUrl)}[/]");
            return CliApp.ExitOk;
        });

        return command;
    }
}
