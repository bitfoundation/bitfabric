using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class CleanCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var pathArgument = new Argument<string?>("path") { Description = "The project folder. Default: the current folder.", Arity = ArgumentArity.ZeroOrOne };

        var command = new Command("clean", "Delete the build outputs git ignores in the project (bin, obj, node_modules, the generated css/js and the rest) so the next build starts from scratch.")
        {
            pathArgument
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var folder = Path.GetFullPath(parseResult.GetValue(pathArgument) ?? ".", cli.Environment.CurrentDirectory);
            var name = Directory.Exists(folder) ? ProjectContext.FindProjectName(folder) : null;

            if (name is null)
            {
                return cli.UsageError("not-a-project", $"{folder} isn't a bit Boilerplate project folder (no *.Web.slnf or *.slnx). Run bit clean in the project's folder.");
            }

            cli.Console.Out.MarkupLine($"Cleaning [bold]{Markup.Escape(name)}[/] [grey]in {Markup.Escape(folder)}[/]");

            var steps = new StepRunner(cli);
            var stoppedBuilds = await ProjectProcesses.StopAsync(cli, steps, folder, cancellationToken);

            var found = ProjectCleaner.Find(folder);
            var (ignored, gitSaid) = await ProjectCleaner.IgnoredAsync(cli, folder, found, cancellationToken);

            if (ignored is null)
            {
                steps.Add("clean-files-left", StepResult.Warning("Left the generated CSS and JavaScript files", "git can't tell them from the project's own here"));

                if (gitSaid is not null)
                {
                    cli.Console.StepHint(gitSaid);
                }
            }

            var outputs = ignored ?? [.. found.Where(output => output.IsFolder)];
            var deletion = new BuildOutputDeletion([], [], 0);
            var holders = FreedFiles.None;

            var result = await steps.RunAsync("clean", "Deleting the build outputs", (progress, _) =>
            {
                deletion = ProjectCleaner.Delete(folder, outputs);

                if (deletion.Failures.Count > 0)
                {
                    holders = ProjectProcesses.Free(cli, deletion.Failures.Select(failure => failure.Path), stoppedBuilds: stoppedBuilds);

                    if (holders.Stopped.Count > 0)
                    {
                        progress($"Deleting the rest after stopping {string.Join(", ", holders.Stopped)}");
                        var again = ProjectCleaner.Delete(folder, outputs.Except(deletion.Deleted));
                        deletion = new([.. deletion.Deleted, .. again.Deleted], again.Failures, deletion.Bytes + again.Bytes);
                        holders = deletion.Failures.Count > 0 ? ProjectProcesses.Free(cli, deletion.Failures.Select(failure => failure.Path), stopBuildProcesses: false) : FreedFiles.None;
                    }
                }

                var done = deletion.Deleted.Count == 0 ? null : $"{ProjectCleaner.Describe(deletion.Deleted)}, {ProjectCleaner.Size(deletion.Bytes)}";

                return Task.FromResult(deletion.Failures.Count == 0
                    ? StepResult.Succeeded(done is null ? "Found no build outputs to delete" : "Deleted the build outputs", done)
                    : StepResult.Failed("Couldn't delete some build outputs", done is null ? null : $"deleted {done}", "Close the IDEs and apps that use the project, then run bit clean again."));
            }, cancellationToken);

            if (result.Status is StepStatus.Failed)
            {
                var left = outputs.Except(deletion.Deleted).Where(output => Path.Exists(output.Path)).Select(output => output.Path).ToList();

                foreach (var line in left.Take(5).Append(left.Count > 5 ? $"and {left.Count - 5} more" : null).Append(holders.InUseBy).OfType<string>())
                {
                    cli.Console.UnwrappedLine("      " + line);
                }

                if (result.FollowUp is not null)
                {
                    cli.Console.Out.MarkupLine($"    {Markup.Escape(result.FollowUp)}");
                }
            }

            return result.Status is StepStatus.Failed ? CliApp.ExitFailed : CliApp.ExitOk;
        });

        return command;
    }
}
