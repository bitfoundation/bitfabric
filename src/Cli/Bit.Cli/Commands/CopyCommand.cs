using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Licensing;
using Bit.Cli.Projects;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class CopyCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var nameArgument = new Argument<string>("new-name") { Description = "The new project's name, e.g. Contoso.Shop." };

        var command = new Command("copy", "Start a new project from a copy of this one: clean this project, copy it into a folder beside it, rename the copy and give it an id, a license, keys and ports of its own.")
        {
            nameArgument
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var newName = parseResult.GetValue(nameArgument)?.Trim() ?? "";
            var current = cli.Environment.CurrentDirectory;

            if (ProjectContext.FindProjectDirectory(current) is not { } folder || ProjectContext.FindProjectName(folder) is not { } oldName)
            {
                return cli.UsageError("not-a-project", $"{current} isn't in a bit Boilerplate project (no *.Web.slnf or *.slnx). Run bit copy in the project to copy.");
            }

            // Names that differ only in case would share the database and the native apps' id
            if (string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
            {
                return cli.UsageError("name-unchanged", $"{oldName} is the name of the project to copy. Give the copy another one.");
            }

            var project = ProjectContext.At(folder, oldName);

            if (RenameCommand.Refusal(project, newName, "bit copy") is { } refusal)
            {
                return cli.UsageError(refusal.Code, refusal.Message);
            }

            var (directory, relocated) = ProjectLocation.Choose(cli.Environment, Path.GetFullPath(Path.Combine("..", newName), folder), newName);

            if (relocated is not null)
            {
                cli.Console.Warn($"{relocated}, so bit creates {newName} in {directory}.");
            }

            if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any())
            {
                return cli.UsageError("folder-not-empty", $"{directory} already exists and isn't empty. Pick another name.");
            }

            var files = await ProjectCopier.FindAsync(cli, folder, cancellationToken);

            if (files.GitSaid is not null)
            {
                return cli.UsageError("not-in-git", $"bit copy takes the files git knows as {oldName}'s, and git couldn't name them: {files.GitSaid}. Commit the project to git first.");
            }

            cli.Console.Out.MarkupLine($"Copying [bold]{Markup.Escape(oldName)}[/] to [bold]{Markup.Escape(newName)}[/] [grey]in {Markup.Escape(directory)}[/]");

            var steps = new StepRunner(cli);
            var copy = ProjectContext.At(directory, newName);
            var renamer = new ProjectRenamer(oldName, newName);

            await CleanCommand.CleanAsync(cli, steps, folder, cancellationToken, whenLeft: StepStatus.Warning);

            if (await CopyAsync(cli, steps, project, copy, files, renamer, cancellationToken) is false)
            {
                cli.Console.Out.WriteLine();
                cli.Console.Out.MarkupLine($"  [red bold]{Markup.Escape(newName)} wasn't created[/]");
                cli.Console.Out.MarkupLine(Directory.Exists(directory)
                    ? $"    {Markup.Escape(oldName)} is as it was. Delete what bit couldn't of the unfinished copy: {Markup.Escape(directory)}"
                    : $"    {Markup.Escape(oldName)} is as it was, and nothing is left of the copy.");

                return CliApp.ExitFailed;
            }

            var copySteps = new ProjectSteps(cli, copy);
            var tracked = files.Files.Where(file => file.IsTracked).Select(file => file with { Path = ProjectCopier.NewPath(file, renamer) }).ToList();

            await steps.RunAsync("git", "Initializing git", (_, token) => copySteps.GitAsync("bit copy", tracked, token), cancellationToken);
            await steps.RunAsync("trial-license", "Getting a trial license", copySteps.TrialLicenseAsync, cancellationToken);
            await steps.RunAsync("git-hooks", "Setting up the git hooks", copySteps.GitHooksAsync, cancellationToken);

            WriteSummary(cli, steps, project, copy);

            return steps.AnyFailed ? CliApp.ExitFailed : CliApp.ExitOk;
        });

        return command;
    }

    /// <summary>Makes the renamed copy with values of its own, or leaves nothing of it.</summary>
    private static async Task<bool> CopyAsync(CliServices cli, StepRunner steps, ProjectContext project, ProjectContext copy, ProjectFiles files, ProjectRenamer renamer, CancellationToken cancellationToken)
    {
        var isWhole = false;

        try
        {
            return isWhole = await SucceedsAsync("copy-files", "Copying the files", (_, token) => Task.Run(() => CopyFiles(token), token))
                && await SucceedsAsync("certificate", "Creating a unique app certificate", new ProjectSteps(cli, copy).AppCertificateAsync);
        }
        finally
        {
            if (isWhole is false)
            {
                FolderRemover.Delete(copy.Directory);
            }
        }

        async Task<bool> SucceedsAsync(string id, string title, Func<Action<string>, CancellationToken, Task<StepResult>> work) => (await steps.RunAsync(id, title, work, cancellationToken)).Status is not StepStatus.Failed;

        StepResult CopyFiles(CancellationToken token)
        {
            var values = new CopiedValues(project.Directory, project.Name, copy.Name);

            try
            {
                ProjectCopier.Copy(files.Files, project.Directory, copy.Directory, renamer, values, token);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
                return StepResult.Failed("Couldn't copy the files", hint: exp.Message);
            }

            var own = string.Join(", ", NewProjectIdentity.Assign(copy.Directory) is null ? values.Names : values.Names.Prepend("id"));

            string[] hints = [.. own.Length > 0 ? [$"New for the copy: {own}."] : Array.Empty<string>(), .. files.HaveChanges ? ["What you haven't committed came along."] : Array.Empty<string>()];

            return StepResult.Succeeded("Copied and renamed the files", RenameCommand.Count(files.Files.Count, "file"), hints.Length > 0 ? string.Join('\n', hints) : null);
        }
    }

    private static void WriteSummary(CliServices cli, StepRunner steps, ProjectContext project, ProjectContext copy)
    {
        cli.Console.Out.WriteLine();
        cli.Console.Out.MarkupLine($"  [green bold]{Markup.Escape(copy.Name)} is a project of its own[/] [grey]in {Markup.Escape(copy.Directory)}[/]");

        var appIds = new[] { copy.MauiProject, copy.LinuxProject }.Zip([project.MauiProject, project.LinuxProject])
            .Where(csproj => copy.AppIdOf(csproj.First) is { } appId && appId == project.AppIdOf(csproj.Second)).Select(csproj => $", the app id in {csproj.First}");

        cli.Console.Out.MarkupLine(Markup.Escape($"    Still {project.Name}'s, where you set them: the web addresses, the services' keys in the appsettings files{string.Concat(appIds)}."));
        cli.Console.Out.MarkupLine("    It has no GitHub repository yet. Once it has one, [bold]bit pipeline[/] gives it secrets of its own.");

        foreach (var followUp in steps.Reports.Where(report => report.Id is not "clean" && report.Result.Status is StepStatus.Failed or StepStatus.Warning).Select(report => report.Result.FollowUp).OfType<string>())
        {
            cli.Console.Out.MarkupLine("    To finish:");
            cli.Console.Commands(followUp);
        }

        cli.Console.Out.MarkupLine($"    Next: [bold]cd {Markup.Escape(ProcessSpec.Quote(ProjectLocation.ForDisplay(cli.Environment.CurrentDirectory, copy.Directory)))}[/], then [bold]bit setup[/].");
    }
}
