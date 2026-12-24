using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class MigrationCommand
{
    public static Command Create(Func<CliServices> services)
    {
        return new Command("migration", "Add and remove the EF Core migrations of a bit Boilerplate project's database, and bundle them for a deployed database. It works in any folder of the project, and finds the project of AppDbContext by its class.")
        {
            Add(services),
            Remove(services),
            Bundle(services)
        };
    }

    private static Command Add(Func<CliServices> services)
    {
        var nameArgument = new Argument<string>("name") { Description = "The migration's name, e.g. AddProductRating." };

        var command = new Command("add", "Add a migration with what changed in the database's model since the last one.")
        {
            nameArgument
        };

        var projectOptions = ProjectOptionsOf(command);

        command.SetAction((parseResult, cancellationToken) =>
        {
            var name = parseResult.GetValue(nameArgument)?.Trim() ?? "";

            return RunAsync(services(), parseResult, projectOptions, cancellationToken, async (steps, migrations) =>
            {
                var before = migrations.MigrationFiles();
                var added = await steps.RunAsync("migration-add", $"Adding the {name} migration", (progress, token) => migrations.AddAsync(name, progress, token), cancellationToken);

                if (added.Status is not StepStatus.Failed)
                {
                    await steps.RunAsync("migration-format", "Formatting the migration", (progress, token) => migrations.FormatAsync(before, progress, token), cancellationToken);
                }
            });
        });

        return command;
    }

    private static Command Remove(Func<CliServices> services)
    {
        var command = new Command("remove", "Remove the last migration, as long as the development database doesn't have it yet.");

        var projectOptions = ProjectOptionsOf(command);

        command.SetAction((parseResult, cancellationToken) => RunAsync(services(), parseResult, projectOptions, cancellationToken, (steps, migrations) =>
            steps.RunAsync("migration-remove", "Removing the last migration", (progress, token) => migrations.RemoveAsync(progress, token), cancellationToken)));

        return command;
    }

    private static Command Bundle(Func<CliServices> services)
    {
        var runtimeOption = new Option<string>("--runtime", "-r") { Description = "The runtime of the machine the bundle runs on, e.g. linux-x64, linux-arm64, win-x64 or osx-arm64.", DefaultValueFactory = _ => "linux-x64" };

        var command = new Command("bundle", "Build efbundle in the folder of the server project that runs AppDbContext: one executable that applies the migrations to a deployed database.")
        {
            runtimeOption
        };

        var projectOptions = ProjectOptionsOf(command);

        command.SetAction((parseResult, cancellationToken) =>
        {
            var cli = services();
            var runtime = parseResult.GetValue(runtimeOption)?.Trim() is { Length: > 0 } value ? value : "linux-x64";

            return RunAsync(cli, parseResult, projectOptions, cancellationToken, async (steps, migrations) =>
            {
                var bundle = await steps.RunAsync("migration-bundle", $"Building the migrations bundle for {runtime}", (progress, token) => migrations.BundleAsync(runtime, progress, token), cancellationToken);

                if (bundle.Status is not StepStatus.Failed)
                {
                    cli.Console.Out.MarkupLine($"    Copy {Markup.Escape(migrations.BundlePath(runtime))} into the deployed app's folder, where it finds the app's settings, and run it there before the new version starts.");
                }
            });
        });

        return command;
    }

    private static ProjectOptions ProjectOptionsOf(Command command)
    {
        var options = new ProjectOptions().SearchedAbove();
        options.ServerApi.Description = "Server.Api's .csproj, which gets AppDbContext's migrations when no .cs file declares that class. Default: src/Server/<name>.Server.Api, or the *.Server.Api.csproj the project's .slnx lists.";
        return options.AddTo(command, options.Project, options.ServerApi);
    }

    private static async Task<int> RunAsync(CliServices cli, ParseResult parseResult, ProjectOptions projectOptions, CancellationToken cancellationToken, Func<StepRunner, ProjectMigrations, Task> work)
    {
        var directory = projectOptions.ProjectDirectory(parseResult, cli, out var folder);

        if (directory is null || ProjectContext.FindProjectName(directory) is not { } name)
        {
            return cli.UsageError("not-a-project", $"{ProjectOptions.NotInAProject(folder)} Run bit migration in the project's folder, or name it with {ProjectOptions.ProjectName}.");
        }

        var (parts, partsError) = projectOptions.Read(parseResult, cli, directory);

        if (partsError is not null)
        {
            return cli.UsageError("project-part-missing", partsError);
        }

        var project = new ProjectContext { Name = name, Directory = directory, Platforms = new HashSet<Platform> { Platform.Web }, Parts = parts };
        var migrations = new ProjectMigrations(cli, project);

        var lookup = migrations.Find();

        if (lookup.Target is not { } target)
        {
            return cli.UsageError(lookup.Code, lookup.Problem);
        }

        if (migrations.HasDatabaseProvider(target) is false)
        {
            return cli.UsageError("database-provider-missing", $"{name} was created with --database Other, so its database has no provider yet. Add the EF Core provider of your database (https://learn.microsoft.com/ef/core/providers) to {Path.GetFileNameWithoutExtension(target.ProjectFile)} and use it in Program.Services.cs, where the template throws NotImplementedException, then run this again.");
        }

        cli.Console.Out.MarkupLine($"[bold]{Markup.Escape(name)}[/]'s database [grey]in {Markup.Escape(directory)}[/]");
        cli.Console.Out.MarkupLine($"[grey]{Markup.Escape(migrations.Describe(target))}[/]");

        var steps = new StepRunner(cli);

        if (await migrations.RestoreAsync(steps, target, cancellationToken))
        {
            await work(steps, migrations);
        }

        var failed = steps.Reports.Where(r => r.Result is { Status: StepStatus.Failed or StepStatus.Warning, FollowUp: not null }).ToList();

        if (failed.Count > 0)
        {
            cli.Console.Out.WriteLine();
            cli.Console.Out.MarkupLine("  [bold]To try again[/]");

            foreach (var report in failed)
            {
                cli.Console.Out.MarkupLine($"    {Markup.Escape(report.Result.FollowUp!)}");
            }

            if (cli.Log.FilePath is { } logPath)
            {
                cli.Console.Out.MarkupLine($"    [grey]All that dotnet ef wrote is in the log:[/] {Markup.Escape(logPath)}");
            }
        }

        return steps.AnyFailed ? CliApp.ExitFailed : CliApp.ExitOk;
    }
}
