using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Spectre.Console;

namespace Bit.Cli.Commands;

/// <summary>bit db: the project's development database, which its Aspire AppHost runs in a container or a SQLite file.</summary>
public static class DbCommand
{
    public static Command Create(Func<CliServices> services)
    {
        return new Command("db", "Reset the project's development database, or open it in DbGate. It works in any folder of the project, and finds the database in the AppHost's code.")
        {
            Reset(services),
            Open(services)
        };
    }

    private static Command Reset(Func<CliServices> services)
    {
        var yesOption = new Option<bool>("--yes", "-y") { Description = "Delete it without asking." };

        var command = new Command("reset", "Delete the development database, so the app's next start creates it again, applies the migrations and seeds it. With Aspire, it stops the app first and deletes the database's container and data volume, or its SQLite file; without, EF Core drops it.")
        {
            yesOption
        };

        var projectOptions = ProjectOptionsOf(command);

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();

            if (Read(cli, parseResult, projectOptions, out var project, out var database) is { } error)
                return error;

            var migrations = new ProjectMigrations(cli, project);

            if (database.ServerResource is null && database.SqliteFiles.Count == 0)
            {
                if (database.HasAppHost)
                    return cli.UsageError("database-missing", $"bit found no database in the AppHost: none of {project.Relative(project.AppHostDirectory)}'s code adds SQL Server, PostgreSQL, MySQL or SQLite.");

                if (migrations.Find() is { Target: null } lookup)
                    return cli.UsageError(lookup.Code, lookup.Problem);
            }

            var what = database.Describe();

            if (parseResult.GetValue(yesOption) is false)
            {
                if (cli.IsInteractive is false || cli.Prompter.CanPrompt is false)
                    return cli.UsageError("needs-yes", $"Resetting {project.Name}'s development database deletes {what}, with all its data. Pass --yes to reset it.");

                if (cli.Prompter.Confirm($"Delete {what}, with all its data?", false) is false)
                {
                    cli.Console.Dim("Nothing was changed.");
                    return CliApp.ExitOk;
                }
            }

            cli.Console.Out.MarkupLine($"Resetting [bold]{Markup.Escape(project.Name)}[/]'s development database [grey]in {Markup.Escape(project.Directory)}[/]");
            cli.Console.Dim($"It deletes {what}.");

            var steps = new StepRunner(cli);

            if (database.HasAppHost && await database.AppHostRunsAsync(cancellationToken))
            {
                var stopped = await steps.RunAsync("db-stop", "Stopping the app", (_, token) => database.StopAppHostAsync(token), cancellationToken);

                if (stopped.Status is StepStatus.Failed)
                    return Finish(cli, steps);
            }

            if (database.ServerResource is { } resource)
            {
                await steps.RunAsync("db-reset", $"Deleting the {resource} container and its data", (_, token) => database.ResetContainerAsync(resource, token), cancellationToken);
            }
            else if (database.SqliteFiles is { Count: > 0 } files)
            {
                await steps.RunAsync("db-reset", "Deleting the SQLite file", (_, _) => Task.FromResult(database.ResetSqlite(files)), cancellationToken);
            }
            else if (await migrations.RestoreAsync(steps, migrations.Find().Target!, cancellationToken))
            {
                await steps.RunAsync("db-reset", "Dropping the database", (progress, token) => migrations.DropAsync(progress, token), cancellationToken);
            }

            return Finish(cli, steps);
        });

        return command;
    }

    private static Command Open(Func<CliServices> services)
    {
        var noOpenOption = new Option<bool>("--no-open") { Description = "Only print DbGate's address." };

        var command = new Command("open", "Open the development database in DbGate, which the AppHost runs next to the app with the database and Redis already connected. The app has to run (bit run).")
        {
            noOpenOption
        };

        var projectOptions = ProjectOptionsOf(command);

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();

            if (Read(cli, parseResult, projectOptions, out var project, out var database) is { } error)
                return error;

            if (database.HasAppHost is false || database.DbGateResource is not { } dbGate)
            {
                // The settings' path is the app's own, which starts in its folder
                var connectionString = database.SqliteFiles is [var file, ..] ? $"Data Source={file}" : database.SettingsConnectionString();
                cli.Console.Out.MarkupLine($"[bold]{Markup.Escape(project.Name)}[/] runs no DbGate. Open its database in any database tool:");
                cli.Console.Out.WriteLine(connectionString ?? $"the connection string in {project.Relative(project.ServerApiDirectory)}/appsettings.Development.json");
                return CliApp.ExitOk;
            }

            if (await database.AppHostRunsAsync(cancellationToken) is false)
                return cli.UsageError("app-not-running", $"DbGate runs next to {project.Name}'s app, which isn't running. Start it with bit run, then run bit db open again.");

            var steps = new StepRunner(cli);
            string? url = null;

            await steps.RunAsync("db-open", "Starting DbGate", async (_, token) =>
            {
                (url, var result) = await database.StartDbGateAsync(dbGate, token);
                return result;
            }, cancellationToken);

            if (url is not null)
            {
                cli.Console.Out.MarkupLine($"  [bold]DbGate[/]  {Markup.Escape(url)}");

                if (parseResult.GetValue(noOpenOption) is false && cli.HasTerminal)
                {
                    ProjectRun.OpenInBrowser(cli, url);
                }
            }

            return Finish(cli, steps);
        });

        return command;
    }

    private static ProjectOptions ProjectOptionsOf(Command command)
    {
        var options = new ProjectOptions().SearchedAbove();
        return options.AddTo(command, options.Project, options.ServerApi, options.AppHost);
    }

    private static int? Read(CliServices cli, ParseResult parseResult, ProjectOptions projectOptions, out ProjectContext project, out ProjectDatabase database)
    {
        project = null!;
        database = null!;

        var directory = projectOptions.ProjectDirectory(parseResult, cli, out var folder);

        if (directory is null || ProjectContext.FindProjectName(directory) is not { } name)
            return cli.UsageError("not-a-project", $"{ProjectOptions.NotInAProject(folder)} Run bit db in the project's folder, or name it with {ProjectOptions.ProjectName}.");

        var (parts, partsError) = projectOptions.Read(parseResult, cli, directory);

        if (partsError is not null)
            return cli.UsageError("project-part-missing", partsError);

        project = new ProjectContext { Name = name, Directory = directory, Platforms = new HashSet<Platform> { Platform.Web }, Parts = parts };
        database = new ProjectDatabase(cli, project);
        return null;
    }

    private static int Finish(CliServices cli, StepRunner steps)
    {
        if (steps.AnyFailed)
        {
            cli.Console.Out.WriteLine();

            foreach (var report in steps.Reports.Where(r => r.Result is { Status: StepStatus.Failed, FollowUp: not null }))
            {
                cli.Console.Out.MarkupLine($"    {Markup.Escape(report.Result.FollowUp!)}");
            }

            return CliApp.ExitFailed;
        }

        if (steps.Reports.Any(r => r is { Id: "db-reset", Result.Status: StepStatus.Succeeded }))
        {
            cli.Console.Out.WriteLine();
            cli.Console.Out.MarkupLine("  [green bold]The database is reset[/]");
            cli.Console.Out.MarkupLine("    [grey]The app's next start creates it, applies the migrations and seeds it: bit run.[/]");
        }

        return CliApp.ExitOk;
    }
}
