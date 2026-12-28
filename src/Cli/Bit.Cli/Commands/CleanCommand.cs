using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class CleanCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var pathArgument = new Argument<string?>("path") { Description = "The folder to clean, any folder. Default: the current folder.", Arity = ArgumentArity.ZeroOrOne };

        var command = new Command("clean", "Delete what can be made again in any folder: the build outputs, downloaded packages and caches git ignores (bin, obj, node_modules, dist, target, the generated css/js and the rest) and the empty folders. Your own files stay.")
        {
            pathArgument
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parseResult.GetValue(pathArgument) ?? ".", cli.Environment.CurrentDirectory));

            if (Directory.Exists(folder) is false)
            {
                return cli.UsageError("no-folder", File.Exists(folder) ? $"{folder} is a file, not a folder." : $"{folder} doesn't exist.");
            }

            var name = ProjectContext.FindProjectName(folder);

            if (name is null && RemoveCommand.KeptFolder(cli, folder, RealPath.Of(folder)) is { } kept)
            {
                return cli.UsageError("unsafe-folder", $"{folder} {kept}, so bit clean won't clean it.");
            }

            cli.Console.Out.MarkupLine($"Cleaning [bold]{Markup.Escape(name ?? Path.GetFileName(folder))}[/] [grey]in {Markup.Escape(folder)}[/]");

            var result = await CleanAsync(cli, new StepRunner(cli), folder, cancellationToken);

            return result.Status is StepStatus.Failed ? CliApp.ExitFailed : CliApp.ExitOk;
        });

        return command;
    }

    /// <param name="whenLeft">What it means to the command that some build outputs couldn't be deleted.</param>
    public static async Task<StepResult> CleanAsync(CliServices cli, StepRunner steps, string folder, CancellationToken cancellationToken, StepStatus whenLeft = StepStatus.Failed)
    {
        var stoppedBuilds = await ProjectProcesses.StopAsync(cli, steps, folder, "the folder's files", cancellationToken);

        var found = ProjectCleaner.Find(folder);
        var (outputs, submodules, gitSaid) = await ProjectCleaner.ChooseAsync(cli, folder, found, cancellationToken);

        if (gitSaid is not null && outputs.Count < found.Count)
        {
            steps.Add("clean-files-left", StepResult.Warning("Left what may be your own files", "git can't tell them from build outputs here"));
            cli.Console.StepHint(gitSaid);
        }

        var deletion = new BuildOutputDeletion([], [], 0);
        var holders = FreedFiles.None;

        var result = await steps.RunAsync("clean", "Deleting the build outputs", (progress, _) =>
        {
            deletion = ProjectCleaner.Delete(outputs);

            if (deletion.Failures.Count > 0)
            {
                holders = ProjectProcesses.Free(cli, deletion.Failures.Select(failure => failure.Path), stoppedBuilds: stoppedBuilds);

                if (holders.Stopped.Count > 0)
                {
                    progress($"Deleting the rest after stopping {string.Join(", ", holders.Stopped)}");
                    var again = ProjectCleaner.Delete(outputs.Except(deletion.Deleted));
                    deletion = new([.. deletion.Deleted, .. again.Deleted], again.Failures, deletion.Bytes + again.Bytes);
                    holders = deletion.Failures.Count > 0 ? ProjectProcesses.Free(cli, deletion.Failures.Select(failure => failure.Path), stopBuildProcesses: false) : FreedFiles.None;
                }
            }

            var emptyFolders = submodules is null ? 0 : ProjectCleaner.DeleteEmptyFolders(folder, submodules);
            var done = deletion.Deleted.Count == 0 && emptyFolders == 0 ? null : $"{ProjectCleaner.Size(deletion.Bytes)}: {ProjectCleaner.Describe(deletion.Deleted, emptyFolders)}";

            return Task.FromResult(deletion.Failures.Count == 0
                ? StepResult.Succeeded(done is null ? "Found no build outputs to delete" : "Deleted the build outputs", done)
                : StepResult.Failed("Couldn't delete some build outputs", done is null ? null : $"deleted {done}", RemoveCommand.Advice(cli, deletion.Failures, holders.Holders, "bit clean")) with { Status = whenLeft });
        }, cancellationToken);

        if (result.Status is not StepStatus.Succeeded)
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

        return result;
    }
}
