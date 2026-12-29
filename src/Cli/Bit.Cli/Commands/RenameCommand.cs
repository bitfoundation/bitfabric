using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class RenameCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var nameArgument = new Argument<string>("new-name") { Description = "The project's new name, e.g. Contoso.Shop." };
        var pathArgument = new Argument<string?>("path") { Description = "The project folder. Default: the current folder.", Arity = ArgumentArity.ZeroOrOne };
        var yesOption = new Option<bool>("--yes", "-y") { Description = "Rename a project that isn't in a git repository without asking." };

        var command = new Command("rename", "Rename a bit Boilerplate project: its files, folders, namespaces and every other place its name appears. On Windows, the apps that run from the project's folder are stopped.")
        {
            nameArgument,
            pathArgument,
            yesOption
        };

        var projectOptions = new ProjectOptions();
        projectOptions.Maui.Description = "Client.Maui's .csproj, whose <ApplicationId> the rename is checked against. Default: src/Client/<name>.Client.Maui, or the *.Maui.csproj the project's .slnx lists under src/Client.";
        projectOptions.AddTo(command, projectOptions.Maui);

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var newName = parseResult.GetValue(nameArgument)?.Trim() ?? "";
            var folder = Path.GetFullPath(parseResult.GetValue(pathArgument) ?? ".", cli.Environment.CurrentDirectory);
            var oldName = ProjectContext.FindProjectName(folder);

            if (Directory.Exists(folder) is false)
            {
                return cli.UsageError("no-folder", $"{folder} doesn't exist. After the new name, which has no spaces, comes the project's folder; without one, bit rename takes the current folder.");
            }

            if (string.IsNullOrEmpty(oldName))
            {
                return cli.UsageError("not-a-project", $"{folder} isn't a bit Boilerplate project folder (no *.Web.slnf or *.slnx). Run bit rename in the project's folder.");
            }

            if (string.Equals(oldName, newName, StringComparison.Ordinal))
            {
                cli.Console.Out.MarkupLine($"The project is already named [bold]{Markup.Escape(oldName)}[/].");
                return CliApp.ExitOk;
            }

            if (RemoveCommand.KeptFolder(cli, Path.TrimEndingDirectorySeparator(folder), RealPath.Of(folder), isProject: true) is { } kept)
            {
                return cli.UsageError("unsafe-folder", $"{folder} {kept}, so bit rename won't change it. Move the project into a folder of its own first.");
            }

            var (parts, partsError) = projectOptions.Read(parseResult, cli, folder);

            if (partsError is not null)
            {
                return cli.UsageError("project-part-missing", partsError);
            }

            var project = ProjectContext.At(folder, oldName, parts);

            if (Refusal(project, newName, "bit rename") is { } refusal)
            {
                return cli.UsageError(refusal.Code, refusal.Message);
            }

            var renamer = new ProjectRenamer(oldName, newName);
            var databaseIsInProject = new ProjectDatabase(cli, project) is { HasAppHost: false, SqliteFiles.Count: > 0 };

            var git = await cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["rev-parse", "--show-toplevel"], WorkingDirectory = folder, Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);
            var inGit = git.Succeeded || ProjectCleaner.IsInRepository(folder);

            if (inGit)
            {
                if (git.Succeeded)
                {
                    git = await cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["status", "--porcelain", "--untracked-files=normal", "--", "."], WorkingDirectory = folder, Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);
                }

                if (git.Succeeded is false)
                {
                    return cli.UsageError("git-failed", $"bit rename needs git to tell whether {folder} has changes that aren't committed, and it didn't: {ProjectCleaner.GitSaid(git)}");
                }

                if (string.IsNullOrWhiteSpace(git.Output) is false)
                {
                    return cli.UsageError("uncommitted-changes", $"{folder} has changes that aren't committed. Commit or stash them first, so the rename can be reviewed and undone with git.");
                }
            }

            if (inGit is false && parseResult.GetValue(yesOption) is false)
            {
                if (cli.IsInteractive is false || cli.Prompter.CanPrompt is false)
                {
                    return cli.UsageError("needs-yes", $"{folder} isn't in a git repository, so the rename can't be undone with git. Pass --yes to rename it anyway.");
                }

                if (cli.Prompter.Confirm($"{folder} isn't in a git repository, so the rename can't be undone with git. Rename {oldName} to {newName} anyway?", false) is false)
                {
                    cli.Console.Dim("Nothing was changed.");
                    return CliApp.ExitOk;
                }
            }

            cli.Console.Out.MarkupLine($"Renaming [bold]{Markup.Escape(oldName)}[/] to [bold]{Markup.Escape(newName)}[/] [grey]in {Markup.Escape(folder)}[/]");

            var steps = new StepRunner(cli);
            var changedFiles = 0;
            var renamedFiles = 0;
            var renamedFolders = 0;

            var stoppedBuilds = await ProjectProcesses.StopAsync(cli, steps, folder, cancellationToken);

            await steps.RunAsync("rename-clean", "Deleting bin, obj and .vs folders", (_, token) => Task.Run(async () =>
            {
                var (outputs, _, _) = await ProjectCleaner.ChooseAsync(cli, folder, [.. ProjectCleaner.Find(folder).Where(ProjectRenamer.IsBuildFolder)], token);
                var deletion = ProjectCleaner.Delete(outputs);
                var freed = FreedFiles.None;

                if (deletion.Failures.Count > 0)
                {
                    freed = ProjectProcesses.Free(cli, deletion.Failures.Select(f => f.Path), stoppedBuilds: stoppedBuilds);

                    if (freed.Stopped.Count > 0)
                    {
                        var again = ProjectCleaner.Delete(outputs.Except(deletion.Deleted));
                        deletion = again with { Deleted = [.. deletion.Deleted, .. again.Deleted] };
                    }
                }

                Log(cli, deletion.Failures);

                return deletion.Failures.Count == 0
                    ? StepResult.Succeeded("Deleted bin, obj and .vs folders", freed.Stopped.Count > 0 ? $"{Count(deletion.Deleted.Count, "folder")}, after stopping {string.Join(", ", freed.Stopped)}" : Count(deletion.Deleted.Count, "folder"))
                    : StepResult.Warning("Couldn't delete every bin, obj and .vs folder", $"{Count(outputs.Count - deletion.Deleted.Count, "folder")} left", hint: Hint(deletion.Failures, freed));
            }, token), cancellationToken);

            // From here on Ctrl+C waits for the end: half a rename is worse than a whole one, which git undoes
            var contents = await steps.RunAsync("rename-contents", "Replacing the name in files", (_, _) => Task.Run(() =>
            {
                var (changed, failures) = renamer.ReplaceInFiles(folder);
                changedFiles = changed;
                Log(cli, failures);

                return failures.Count == 0
                    ? StepResult.Succeeded("Replaced the name in files", Count(changed, "file"))
                    : StepResult.Failed("Couldn't replace the name in every file", $"{Count(failures.Count, "file")} failed", hint: Hint(failures, ProjectProcesses.Free(cli, failures.Select(f => f.Path), stopBuildProcesses: false)));
            }), CancellationToken.None);

            if (contents.Status is StepStatus.Failed)
            {
                steps.Add("rename-paths", StepResult.Skipped("Didn't rename files and folders", "some files still have the old name"));
            }
            else
            {
                await steps.RunAsync("rename-paths", "Renaming files and folders", (_, _) => Task.Run(() =>
                {
                    var (files, folders, failures) = renamer.RenamePaths(folder);
                    renamedFiles = files;
                    renamedFolders = folders;
                    Log(cli, failures);

                    return failures.Count == 0
                        ? StepResult.Succeeded("Renamed files and folders", $"{Count(files, "file")}, {Count(folders, "folder")}")
                        : StepResult.Failed("Couldn't rename every file and folder", $"{Count(failures.Count, "item")} failed", hint: Hint(failures, ProjectProcesses.Free(cli, failures.Select(f => f.Path), stopBuildProcesses: false)));
                }), CancellationToken.None);
            }

            cli.Console.Out.WriteLine();
            cli.Console.Out.MarkupLine(steps.AnyFailed
                ? $"  [yellow bold]The rename to {Markup.Escape(newName)} needs a look[/]"
                : $"  [green bold]{Markup.Escape(oldName)} is now {Markup.Escape(newName)}[/]");
            cli.Console.Out.MarkupLine($"    {Count(changedFiles, "file")} changed, {Count(renamedFiles, "file")} and {Count(renamedFolders, "folder")} renamed.");

            if (steps.AnyFailed && cli.Log.FilePath is { } logPath)
            {
                cli.Console.Out.MarkupLine($"    [grey]Every failure is in the log:[/] {Markup.Escape(logPath)}");
            }

            if (steps.AnyFailed is false)
            {
                if (databaseIsInProject is false)
                {
                    cli.Console.Out.MarkupLine("    The app starts with a new development database, named after the project. The old one keeps its data.");
                }

                cli.Console.Out.MarkupLine(inGit
                    ? "    Next: review the changes with [bold]git diff[/], then run [bold]bit setup[/] to restore and build."
                    : "    Next: run [bold]bit setup[/] to restore and build.");
            }

            if (inGit)
            {
                cli.Console.Out.MarkupLine($"    {(steps.AnyFailed ? "Undo it before you run it again" : "To undo it")}: [bold]git checkout .[/] and [bold]git clean -fd .[/] in the project's folder. Files git ignores, such as .env, keep the new name.");
            }

            if (string.Equals(Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)), oldName, StringComparison.OrdinalIgnoreCase))
            {
                cli.Console.Out.MarkupLine($"    [grey]The project folder is still named {Markup.Escape(oldName)}. Rename it after closing the editors and terminals that are in it.[/]");
            }

            return steps.AnyFailed ? CliApp.ExitFailed : CliApp.ExitOk;
        });

        return command;
    }

    /// <summary>Why the project can't get this name, or null when it can.</summary>
    /// <param name="command">The command that gives it the name, bit rename or bit copy.</param>
    public static (string Code, string Message)? Refusal(ProjectContext project, string newName, string command)
    {
        var typeNames = TypeNames.FromFolder(project.Directory);
        var namespaceNames = NamespaceNames.FromFolder(project.Directory, project.Name);

        if (ProjectName.Validate(newName, typeNames, namespaceNames) is { } nameError)
            return ("name-invalid", $"{nameError} Try: {command} {ProjectName.Suggest(newName, typeNames, namespaceNames)}");

        if (TypeNames.FindFile(project.Directory, project.Name) is { } typeFile)
            return ("name-is-a-type", $"The project's name, {project.Name}, is also the name of a type in its code, as in {Path.GetRelativePath(project.Directory, typeFile)}, so {command} can't tell which {project.Name} to change. Rename that type first, or create the project again with bit new and another name.");

        var renamer = new ProjectRenamer(project.Name, newName);

        if (project.AppId is { } appId && ProjectName.IsValidAppId(appId) && ProjectName.IsValidAppId(renamer.Replace(appId)) is false)
            return ("app-id-invalid", $"The rename would give the native apps the app id {renamer.Replace(appId)}, and each part of an app id must start with a Latin letter. Use Latin letters in the name, or set <ApplicationId> in {project.MauiProject} first.");

        return null;
    }

    public static string Count(int count, string noun) => $"{count} {noun}{(count == 1 ? "" : "s")}";

    private static string Describe(PathFailure failure) => $"{failure.Path}: {failure.Reason}";

    private static string Hint(IReadOnlyList<PathFailure> failures, FreedFiles freed) => freed.InUseBy is { } holders ? $"{Describe(failures[0])}\n{holders}" : Describe(failures[0]);

    private static void Log(CliServices cli, IReadOnlyList<PathFailure> failures)
    {
        foreach (var failure in failures)
        {
            cli.Log.Write($"rename: {Describe(failure)}");
        }
    }
}
