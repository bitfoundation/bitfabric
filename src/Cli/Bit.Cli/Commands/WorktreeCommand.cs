using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Telemetry;
using Spectre.Console;

namespace Bit.Cli.Commands;

/// <summary>
/// bit worktree: a git worktree per task, next to the repository's main working tree, so that several tasks, chats or
/// agents work side by side without switching a branch under one another.
/// </summary>
public static class WorktreeCommand
{
    public static Command Create(Func<CliServices> services)
    {
        return new Command("worktree", "Work on a task in a git worktree of its own: add one on its own branch off an up-to-date main, list them, and remove one for good, even while an app or a build still uses its files. add and remove also bring the main working tree up to date with origin.")
        {
            Add(services),
            List(services),
            Remove(services)
        };
    }

    private static Command Add(Func<CliServices> services)
    {
        var branchArgument = new Argument<string>("branch") { Description = "The task's branch, e.g. jane/42/cart-discounts. A new one starts off main; one that exists here or on origin is checked out." };
        var fromOption = new Option<string?>("--from") { Description = "What a new branch starts from. Default: origin's default branch, fetched first, else main." };
        var pathOption = new Option<string?>("--path") { Description = "The worktree's folder. Default: <repository>.Worktrees/<the branch's last part>, next to the repository's main working tree.", HelpName = "folder" };

        var command = new Command("add", "Add a worktree for a task, on its own branch, and copy into it the local files git ignores that the app and the AI tools read (.env, *.local.json and the Firebase config files).")
        {
            branchArgument,
            fromOption,
            pathOption
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var branch = parseResult.GetValue(branchArgument)?.Trim() ?? "";

            if (await Worktrees.FindAsync(cli, cli.Environment.CurrentDirectory, cancellationToken) is not { } worktrees)
                return NotInARepository(cli);

            if (await worktrees.IsValidBranchNameAsync(branch, cancellationToken) is false)
                return cli.UsageError("branch-invalid", $"'{branch}' isn't a name git takes for a branch.");

            var folder = Path.TrimEndingDirectorySeparator(parseResult.GetValue(pathOption) is { Length: > 0 } path ? Path.GetFullPath(path, cli.Environment.CurrentDirectory) : worktrees.DefaultFolder(branch));

            if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                return cli.UsageError("folder-not-empty", $"{folder} is already there. Pick another folder with --path, or remove that one with bit worktree remove.");

            if ((await worktrees.ListAsync(cancellationToken)).FirstOrDefault(w => w.Branch == branch) is { } taken)
                return cli.UsageError("branch-checked-out", $"{branch} is already checked out in {taken.Folder}. Work there, or remove it with bit worktree remove {taken.Name}.");

            cli.Console.Out.MarkupLine($"Adding a worktree for [bold]{Markup.Escape(branch)}[/] [grey]in {Markup.Escape(folder)}[/]");

            var steps = new StepRunner(cli);
            var from = parseResult.GetValue(fromOption)?.Trim();

            if (await worktrees.HasRemoteAsync("origin", cancellationToken))
            {
                await FetchAsync(steps, worktrees, cancellationToken);
                await UpdateMainAsync(steps, worktrees, cancellationToken);
            }

            from = from is { Length: > 0 } ? from : await worktrees.DefaultBaseAsync(cancellationToken);

            var added = await steps.RunAsync("worktree-add", "Adding the worktree", async (_, token) =>
            {
                var (result, how) = await worktrees.AddAsync(folder, branch, from, token);
                return result.Succeeded
                    ? StepResult.Succeeded($"Added the worktree on {branch}", how)
                    : StepResult.Failed("Couldn't add the worktree", DiagnosticCodes.FirstErrorLine(result.Output) ?? $"git worktree add ended with exit code {result.ExitCode}") with { Attempt = result.Spec?.Attempt };
            }, cancellationToken);

            if (added.Status is StepStatus.Failed)
                return CliApp.ExitFailed;

            await steps.RunAsync("worktree-local-files", "Copying the local files git ignores", async (_, token) =>
            {
                var copied = await worktrees.CopyLocalFilesAsync(folder, token);
                return copied.Count == 0
                    ? StepResult.Skipped("No local files to copy", "the main working tree has none that git ignores")
                    : StepResult.Succeeded($"Copied {Plural(copied.Count, "local file")}", string.Join(", ", copied));
            }, cancellationToken);

            cli.Console.Out.WriteLine();
            cli.Console.Out.MarkupLine($"  [green bold]{Markup.Escape(folder)}[/]");
            cli.Console.Out.MarkupLine($"    [grey]Work, build and run the app from there. bit worktree remove {Markup.Escape(Path.GetFileName(folder))} deletes it once the task is over.[/]");

            return CliApp.ExitOk;
        });

        return command;
    }

    private static Command List(Func<CliServices> services)
    {
        var command = new Command("list", "List the repository's worktrees: their branches, what isn't committed or pushed, and each branch's pull request on GitHub.");

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();

            if (await Worktrees.FindAsync(cli, cli.Environment.CurrentDirectory, cancellationToken) is not { } worktrees)
                return NotInARepository(cli);

            var all = await worktrees.ListAsync(cancellationToken);
            var states = await Task.WhenAll(all.Select(w => worktrees.StateAsync(w, cancellationToken)));
            var pullRequests = await worktrees.PullRequestsAsync(cancellationToken);

            var table = new Table().Border(TableBorder.Simple).AddColumns("Folder", "Branch", "Not committed", "Not pushed", "Pull request");

            foreach (var (worktree, (changed, notPushed)) in all.Zip(states))
            {
                var name = worktree.IsMain ? $"{worktree.Folder} [grey](main)[/]" : Markup.Escape(worktree.Name);
                var branch = worktree.Branch ?? (worktree.Head is { Length: >= 7 } head ? $"detached at {head[..7]}" : "detached");
                var pr = worktree.Branch is not null && pullRequests.TryGetValue(worktree.Branch, out var found) ? $"#{found.Number} {found.State}" : "";

                table.AddRow(
                    name + (worktree.FolderIsGone ? " [yellow](folder gone)[/]" : "") + (worktree.IsLocked ? " [grey](locked)[/]" : ""),
                    Markup.Escape(branch),
                    changed is { } c ? (c == 0 ? "[grey]-[/]" : Plural(c, "file")) : "[grey]?[/]",
                    notPushed is { } n ? (n == 0 ? "[grey]-[/]" : Plural(n, "commit")) : "[grey]?[/]",
                    Markup.Escape(pr));
            }

            cli.Console.Out.Write(table);
            cli.Console.Out.MarkupLine($"[grey]Worktrees of {Markup.Escape(worktrees.MainFolder)}. bit worktree remove <folder or branch> deletes one.[/]");

            return CliApp.ExitOk;
        });

        return command;
    }

    private static Command Remove(Func<CliServices> services)
    {
        var worktreeArgument = new Argument<string>("worktree") { Description = "The worktree: its folder, the folder's name or its branch." };
        var yesOption = new Option<bool>("--yes", "-y") { Description = "Remove it without asking." };
        var deleteBranchOption = new Option<bool>("--delete-branch") { Description = "Also delete its branch from this repository, e.g. once its pull request is merged. origin keeps its copy." };

        var command = new Command("remove", "Delete a worktree for good, the way bit remove deletes a folder: it stops the apps and builds that run from it or keep its files in use, deletes the folder and takes it off the repository's worktrees.")
        {
            worktreeArgument,
            yesOption,
            deleteBranchOption
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var name = parseResult.GetValue(worktreeArgument)?.Trim() ?? "";

            if (await Worktrees.FindAsync(cli, cli.Environment.CurrentDirectory, cancellationToken) is not { } worktrees)
                return NotInARepository(cli);

            var all = await worktrees.ListAsync(cancellationToken);

            if (Worktrees.Find(all, name, cli.Environment.CurrentDirectory) is not { } worktree)
            {
                var others = all.Where(w => w.IsMain is false).Select(w => w.Branch is null ? w.Name : $"{w.Name} ({w.Branch})").ToList();
                return cli.UsageError("worktree-missing", others.Count == 0
                    ? $"{worktrees.MainFolder} has no worktree but its main working tree."
                    : $"No worktree is {name}. Its worktrees: {string.Join(", ", others)}.");
            }

            if (worktree.IsMain)
                return cli.UsageError("main-worktree", $"{worktree.Folder} is the repository's main working tree, which bit worktree remove keeps. bit remove deletes a folder, that one included.");

            var exitCode = CliApp.ExitOk;

            if (worktree.FolderIsGone)
            {
                var forgotten = await worktrees.ForgetAsync(worktree, cancellationToken);
                cli.Console.Step(forgotten.Succeeded ? StepStatus.Succeeded : StepStatus.Failed, forgotten.Succeeded ? "Removed it from the repository's worktrees" : "Couldn't remove it from the repository's worktrees", forgotten.Succeeded ? "its folder was already gone" : DiagnosticCodes.FirstErrorLine(forgotten.Output));
                exitCode = forgotten.Succeeded ? CliApp.ExitOk : CliApp.ExitFailed;
            }
            else
            {
                exitCode = await RemoveCommand.RemoveAsync(cli, worktree.Folder, parseResult.GetValue(yesOption), "bit worktree remove", cancellationToken);
            }

            if (exitCode != CliApp.ExitOk)
                return exitCode;

            if ((await worktrees.ListAsync(cancellationToken)).Any(w => string.Equals(w.Folder, worktree.Folder, StringComparison.OrdinalIgnoreCase)))
            {
                var forgotten = await worktrees.ForgetAsync(worktree, cancellationToken);

                if (forgotten.Succeeded is false)
                {
                    cli.Console.Fail($"{worktree.Folder} is still on the repository's worktrees.", forgotten.Spec?.Attempt);
                    return CliApp.ExitFailed;
                }
            }

            if (parseResult.GetValue(deleteBranchOption) && worktree.Branch is { } branch)
            {
                var deleted = await worktrees.DeleteBranchAsync(branch, cancellationToken);
                cli.Console.Step(deleted.Succeeded ? StepStatus.Succeeded : StepStatus.Warning, deleted.Succeeded ? $"Deleted the branch {branch}" : $"Couldn't delete the branch {branch}", deleted.Succeeded ? null : DiagnosticCodes.FirstErrorLine(deleted.Output));
            }
            else if (worktree.Branch is { } kept)
            {
                cli.Console.Dim($"The branch {kept} stays in the repository; --delete-branch deletes it too.");
            }

            if (await worktrees.HasRemoteAsync("origin", cancellationToken))
            {
                var steps = new StepRunner(cli);
                await FetchAsync(steps, worktrees, cancellationToken);
                await UpdateMainAsync(steps, worktrees, cancellationToken);
            }

            return CliApp.ExitOk;
        });

        return command;
    }

    private static Task<StepResult> FetchAsync(StepRunner steps, Worktrees worktrees, CancellationToken cancellationToken) =>
        steps.RunAsync("worktree-fetch", "Fetching origin", async (_, token) =>
        {
            var fetched = await worktrees.FetchAsync(token);
            return fetched.Succeeded ? StepResult.Succeeded("Fetched origin") : StepResult.Warning("Couldn't fetch origin", DiagnosticCodes.FirstErrorLine(fetched.Output) ?? $"git fetch ended with exit code {fetched.ExitCode}", hint: "bit worktree goes on with what this repository has of origin.");
        }, cancellationToken);

    /// <summary>
    /// Moves the main working tree up to origin's default branch when it is on that branch, so the next chat opened on the
    /// repository reads what the merged pull requests changed, AGENTS.md and the skills included. git refuses when the main
    /// working tree has commits origin doesn't, or a change not committed that the new commits would overwrite.
    /// </summary>
    private static Task<StepResult> UpdateMainAsync(StepRunner steps, Worktrees worktrees, CancellationToken cancellationToken) =>
        steps.RunAsync("worktree-main", "Bringing the main working tree up to date", async (_, token) =>
        {
            var upstream = await worktrees.DefaultBaseAsync(token);

            if (upstream.StartsWith("origin/", StringComparison.Ordinal) is false)
                return StepResult.Skipped("Left the main working tree as it is", "origin has no default branch here");

            var branch = upstream["origin/".Length..];

            var current = await worktrees.MainBranchAsync(token);

            if (current != branch)
                return StepResult.Skipped("Left the main working tree as it is", current is null ? "its HEAD is detached" : $"it is on {current}, not {branch}");

            var behind = await worktrees.CountAsync($"HEAD..{upstream}", token);

            if (behind is 0)
                return StepResult.Succeeded("The main working tree is up to date", $"on {upstream}");

            var merged = await worktrees.FastForwardMainAsync(upstream, token);

            return merged.Succeeded
                ? StepResult.Succeeded($"Brought the main working tree up to {upstream}", behind is { } count ? Plural(count, "new commit") : null)
                : StepResult.Warning("Couldn't bring the main working tree up to date", DiagnosticCodes.FirstErrorLine(merged.Output) ?? $"git merge ended with exit code {merged.ExitCode}", hint: $"Run git pull in {worktrees.MainFolder} once what is in the way is settled.");
        }, cancellationToken);

    private static int NotInARepository(CliServices cli) =>
        cli.UsageError("not-a-repository", $"{cli.Environment.CurrentDirectory} isn't in a git repository. Run bit worktree in the repository or in one of its worktrees.");

    private static string Plural(int count, string what) => count == 1 ? $"1 {what}" : $"{count} {what}s";
}
