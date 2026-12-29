using System.CommandLine;
using System.Globalization;
using System.Runtime.InteropServices;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tools;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class RemoveCommand
{
    private const int ShownFailures = 3;
    private const string InBackground = "the last of its files go in the background";
    private const string TookLonger = "it took longer than bit waits";

    /// <summary>
    /// The longest bit remove waits, in all: for git, for the apps it stops and for the files they let go of. The time a person
    /// takes to answer its question doesn't count.
    /// </summary>
    public static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>Makes bit remove wait less than <see cref="WaitLimit"/>, never more, in seconds. The tests use it.</summary>
    public const string WaitLimitVariable = "BIT_CLI_REMOVE_WAIT_SECONDS";

    /// <summary>The checks of what deleting the folder would lose get this share of the time, so stopping the apps and deleting have the rest.</summary>
    private const double ChecksShare = 0.3;

    /// <summary>The last second, or half of a shorter time, kept for stopping what still holds the folder and deleting what's left.</summary>
    private static readonly TimeSpan ForcingTime = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Moving a folder's contents one by one is quick, but a folder can have any number of them.</summary>
    private static readonly TimeSpan MovingTime = TimeSpan.FromSeconds(1);

    public static Command Create(Func<CliServices> services)
    {
        var pathArgument = new Argument<string?>("path") { Description = "The folder to delete, any folder. Default: the current folder, but not with --yes.", Arity = ArgumentArity.ZeroOrOne };
        var yesOption = new Option<bool>("--yes", "-y") { Description = "Delete it without asking." };

        var command = new Command("remove", "Delete any folder for good, in 10 seconds at most: it stops the apps that keep its files in use, and once it's done waiting, whatever still holds them. A git worktree is taken off its repository's worktrees too.")
        {
            pathArgument,
            yesOption
        };

        command.SetAction((parseResult, cancellationToken) =>
        {
            var cli = services();
            var path = parseResult.GetValue(pathArgument);
            var yes = parseResult.GetValue(yesOption);

            // An empty name is a script's variable that isn't set
            if (path is null ? yes : string.IsNullOrWhiteSpace(path))
                return Task.FromResult(cli.UsageError("folder-not-named", "Name the folder to delete. bit remove . --yes deletes the current one."));

            var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path ?? ".", cli.Environment.CurrentDirectory));

            return RemoveAsync(cli, folder, yes, "bit remove", cancellationToken);
        });

        return command;
    }

    /// <summary>
    /// Deletes the folder for good, the way bit remove does, which bit worktree remove does too, under its own name
    /// (<paramref name="command"/>) in what it says.
    /// </summary>
    /// <param name="deletedBranch">The branch that is deleted once the folder is.</param>
    public static async Task<int> RemoveAsync(CliServices cli, string folder, bool yes, string command, CancellationToken cancellationToken, string? deletedBranch = null)
    {
        var limit = WaitLimitOf(cli);
        var wait = Deadline.After(limit);
        var checks = new GitChecks(cli, wait.Earlier(limit * (1 - ChecksShare)));
        var polite = Polite(wait, limit);

        if (Directory.Exists(folder) is false)
        {
            return cli.UsageError("no-folder", File.Exists(folder) ? $"{folder} is a file, not a folder." : $"{folder} doesn't exist.");
        }

        var realFolder = RealPath.Of(folder);

        if (KeptFolder(cli, folder, realFolder) is { } kept)
        {
            return cli.UsageError("unsafe-folder", $"{folder} {kept}, so {command} won't delete it.");
        }

        if (await RepositoryOfTheCurrentFolderAsync(checks, realFolder, cancellationToken) is { } current)
        {
            return cli.UsageError("unsafe-folder", $"{folder} holds the git repository of {current}, the folder you're in, so {command} won't delete it from there. Run it from outside that repository's worktrees.");
        }

        // Deleting a symbolic link or a junction deletes the link alone, which loses nothing of the folder it leads to.
        var isLink = new DirectoryInfo(folder).LinkTarget is not null;
        var git = isLink ? null : await FindGitAsync(checks, folder, realFolder, cancellationToken);
        var losses = isLink ? [] : await FindLossesAsync(checks, folder, git, deletedBranch is not null, cancellationToken);

        if (checks.TimedOut || (git is null && isLink is false && ProjectCleaner.IsInRepository(folder)))
        {
            losses.Add($"git didn't answer{(checks.TimedOut ? " in time" : "")}, so bit couldn't check everything deleting it would lose.");
        }

        var everything = git is null ? "everything in it" : "everything in it, also what git ignores, such as .env files and local databases";

        if (yes)
        {
            WriteLosses(cli, losses);
        }
        else if (cli.IsInteractive is false || cli.Prompter.CanPrompt is false)
        {
            WriteLosses(cli, losses);
            return cli.UsageError("needs-yes", $"Deleting {folder} and {everything} can't be undone. Pass --yes to delete it.");
        }
        else
        {
            bool confirmed;

            // The time someone takes to answer isn't bit's own waiting
            using (wait.Pause())
            {
                var question = $"Delete {folder} and {everything}{(git is { IsLinkedWorktree: true, IsRoot: true } ? ", and remove it from its repository's worktrees" : "")}{(deletedBranch is null ? "" : $", and delete its branch {deletedBranch}")}?";
                confirmed = cli.Prompter.Confirm(string.Join('\n', losses.Append(question)), false);
            }

            if (confirmed is false)
            {
                cli.Console.Dim("Nothing was changed.");
                return CliApp.ExitOk;
            }
        }

        var name = Path.GetFileName(folder);
        cli.Console.Out.MarkupLine($"Removing [bold]{Markup.Escape(name)}[/] [grey]in {Markup.Escape(folder)}[/]");

        var steps = new StepRunner(cli);
        Removal? removal = null;

        var stoppedBuilds = await ProjectProcesses.StopAsync(cli, steps, folder, "the folder's files", cancellationToken, polite);
        LeaveFolder(folder);

        var canAsk = cli.Environment.IsWindows && cli.Environment.IsElevated is false && cli.IsInteractive;

        var result = await steps.RunAsync("remove", "Deleting the folder", (progress, token) => Task.Run(() =>
        {
            removal = Delete(cli, folder, stoppedBuilds, polite, wait, progress, token);
            return removal.NeedsAdministrator && canAsk ? StepResult.Warning("Some of the folder needs administrator rights", removal.Result.Detail) : removal.Result;
        }, token), cancellationToken);

        if (canAsk && removal is { NeedsAdministrator: true })
        {
            using (wait.Pause())
            {
                await AdministratorNeeds.AskAsync(cli, cancellationToken);
            }

            try
            {
                result = await steps.RunAsync("remove-as-administrator", "Deleting the folder as administrator", async (_, token) =>
                {
                    if (cli.Administrator is { } administrator && await administrator.DeleteFolderAsync(folder, wait.Left, token) is { } deleted)
                    {
                        removal = AfterAdministrator(cli, folder, deleted, new FreedFiles([], removal.Holders) { HasEngine = removal.HasEngine });
                    }

                    return removal.Result;
                }, cancellationToken);
            }
            finally
            {
                await AdministratorNeeds.EndAsync(cli);
            }
        }

        if (git is { IsLinkedWorktree: true, IsRoot: true } && File.Exists(Path.Combine(folder, ".git")) is false && File.Exists(Path.Combine(git.TopLevel, ".git")) is false)
        {
            await steps.RunAsync("worktree", "Removing it from its repository's worktrees", (_, token) => RemoveWorktreeAsync(cli, git, wait, token), cancellationToken);
        }

        cli.Console.Out.WriteLine();

        if (result.Status is StepStatus.Failed)
        {
            cli.Console.Out.MarkupLine($"  [yellow bold]Some of {Markup.Escape(name)} is left[/]");
            cli.Console.Out.MarkupLine($"    {Markup.Escape(Advice(cli, removal?.Left ?? [], removal?.Holders ?? [], $"bit remove {ProcessSpec.ShellQuote(folder, cli.Environment.Os)}", removal is { AsAdministrator: true }))}");

            if (cli.Log.FilePath is { } logPath)
            {
                cli.Console.Out.MarkupLine($"    [grey]Every file that's left is in the log:[/] {Markup.Escape(logPath)}");
            }

            return CliApp.ExitFailed;
        }

        cli.Console.Out.MarkupLine($"  [green bold]Removed {Markup.Escape(name)}[/]");

        if (removal is { OnlyEmptyFoldersLeft: true, Holders: var inFolder })
        {
            var them = inFolder.Count > 1 ? "them" : "it";
            var leave = removal.HasEngine ? $"WSL or your containers run on {them}, so delete the folder after the next restart."
                : removal.TerminalInFolder && inFolder.Count == 1 ? $"Run cd {ProcessSpec.ShellQuote(Path.GetDirectoryName(folder)!, cli.Environment.Os)}, then delete the folder."
                : $"Close {them}, then delete the folder.";
            cli.Console.Out.MarkupLine($"    [grey]{Markup.Escape(folder)} stays, empty, while {Markup.Escape(Describe(inFolder))} {(inFolder.Count > 1 ? "are" : "is")} in it. {Markup.Escape(leave)}[/]");
        }

        return CliApp.ExitOk;
    }

    private static Deadline Polite(Deadline wait, TimeSpan limit) => wait.Earlier(limit / 2 < ForcingTime ? limit / 2 : ForcingTime);

    private static TimeSpan WaitLimitOf(CliServices cli)
    {
        return double.TryParse(cli.Environment.GetVariable(WaitLimitVariable), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds >= 0 && TimeSpan.FromSeconds(seconds) < WaitLimit
            ? TimeSpan.FromSeconds(seconds)
            : WaitLimit;
    }

    private sealed record Removal(StepResult Result)
    {
        public bool OnlyEmptyFoldersLeft { get; init; }

        public bool TerminalInFolder { get; init; }

        /// <summary>The apps that keep what's left, and this terminal when it's in the empty folder.</summary>
        public IReadOnlyList<string> Holders { get; init; } = [];

        /// <inheritdoc cref="FreedFiles.HasEngine"/>
        public bool HasEngine { get; init; }

        public IReadOnlyList<PathFailure> Left { get; init; } = [];

        public bool AsAdministrator { get; init; }

        public bool NeedsAdministrator => Left.Any(failure => failure.Cause is FailureCause.NoRights);
    }

    /// <summary>What to do about the files that couldn't be deleted, by what kept them.</summary>
    internal static string Advice(CliServices cli, IReadOnlyList<PathFailure> left, IReadOnlyList<string> holders, string command, bool asAdministrator = false)
    {
        var inUse = holders.Count > 0 || left.Any(failure => failure.Cause is FailureCause.InUse);
        var noRights = left.Any(failure => failure.Cause is FailureCause.NoRights);
        var needsAdministrator = noRights && cli.Environment.IsWindows && asAdministrator is false && cli.Environment.IsElevated is false;

        return (inUse, needsAdministrator, noRights) switch
        {
            (true, true, _) => $"Close the apps that use these files, then run {command} again in a terminal opened as administrator.",
            (true, _, _) => $"Close the apps that use these files, then run {command} again.",
            (_, true, _) => $"This folder needs administrator rights. Run {command} again in a terminal opened as administrator.",
            (_, _, true) when cli.Environment.IsWindows => "Windows doesn't let even an administrator delete these files.",
            (_, _, true) => "Your account isn't allowed to delete these files. Delete them with sudo.",
            _ => $"An app may still use these files. Close it, then run {command} again."
        };
    }

    /// <summary>
    /// Deletes the folder. Until <paramref name="polite"/> is over, it stops only the build processes that hold its files, as
    /// bit clean does, and while another app holds them it waits, trying again, for the app to let go. Then it stops whatever
    /// still holds them, but bit itself, the terminal it runs in and what <see cref="SparedApps"/> never stops, and deletes what's left in the time
    /// <paramref name="wait"/> leaves. When even that isn't enough, the folder is moved aside at once and the rest is deleted
    /// in the background, so bit never waits for a big folder longer than it waits for anything else.
    /// </summary>
    private static Removal Delete(CliServices cli, string folder, IReadOnlySet<int> stoppedBuilds, Deadline polite, Deadline wait, Action<string> progress, CancellationToken cancellationToken)
    {
        var stopped = new List<string>();
        IReadOnlyList<PathFailure> held = [];
        FolderDeletion deletion;

        while (true)
        {
            deletion = FolderRemover.Delete(folder, polite, cancellationToken);

            if (deletion.Failures.Count > 0)
            {
                held = deletion.Failures;
            }

            if (deletion.IsGone || deletion.Unfinished)
                break;

            var freed = deletion.Failures.Count > 0 ? ProjectProcesses.Free(cli, deletion.Failures.Select(f => f.Path), stoppedBuilds: stoppedBuilds, deadline: polite) : FreedFiles.None;
            var inIt = deletion.OnlyEmptyFoldersLeft ? ProjectProcesses.FreeFolder(cli, folder, stoppedBuilds, polite) : FreedFiles.None;
            stopped.AddRange([.. freed.Stopped, .. inIt.Stopped]);

            if (polite.IsOver)
                break;

            if (freed.Stopped.Count + inIt.Stopped.Count > 0)
                continue;

            // Waiting helps only while an app holds the folder that bit can stop once it's done waiting
            List<string> holders = [.. freed.Holders.Concat(inIt.Holders.Except(inIt.Spared))];

            if (holders.Count == 0)
                break;

            var seconds = (int)Math.Ceiling(polite.Left.TotalSeconds);
            progress($"In {seconds}s bit stops {Describe(holders)}, unless {(holders.Count > 1 ? "they let" : "it lets")} go of the folder");
            cancellationToken.WaitHandle.WaitOne(polite.AtMost(RetryInterval));
            cancellationToken.ThrowIfCancellationRequested();
        }

        var forced = FreedFiles.None;

        if (deletion.IsGone is false)
        {
            // The files that were held when bit last got to them, or, when it never did, the folder's own, as many as Windows checks at once
            forced = ProjectProcesses.ForceFree(cli, folder, held.Count > 0 ? held.Select(f => f.Path) : [folder], wait);
            stopped.AddRange(forced.Stopped);
            deletion = FolderRemover.Delete(folder, wait, cancellationToken);

            if (deletion.Failures.Count > 0)
            {
                held = deletion.Failures;
            }
        }

        IReadOnlyList<PathFailure> lastFailures = [.. held.Where(f => Path.Exists(f.Path))];

        var after = stopped.Count > 0 ? $"after stopping {string.Join(", ", stopped.Distinct())}" : null;

        if (deletion.Unfinished && deletion.Failures.Count == 0)
        {
            if (FinishInBackground(cli, folder) is { } aside)
            {
                cli.Log.Write($"remove: moved {folder} to {aside}, which is deleted in the background");

                if (Directory.Exists(folder))
                    return EmptyFoldersLeft(cli, folder, forced, inBackground: true);

                return new(StepResult.Succeeded("Deleted the folder", string.Join("; ", new[] { after, InBackground }.OfType<string>())));
            }

            lastFailures = lastFailures.Count > 0 ? lastFailures : [new PathFailure(folder, TookLonger)];
        }
        else if (deletion.IsGone)
        {
            return new(StepResult.Succeeded("Deleted the folder", after));
        }

        return deletion.OnlyEmptyFoldersLeft ? EmptyFoldersLeft(cli, folder, forced) : FilesLeft(cli, lastFailures, forced.Holders) with { HasEngine = forced.HasEngine };
    }

    /// <summary>
    /// Deletes the folder in the process that has administrator rights, for the bit that asked for them. It stops no app: only bit
    /// itself knows which terminal it runs in.
    /// </summary>
    public static AdministratorDeletion DeleteAsAdministrator(CliServices cli, string folder, TimeSpan limit)
    {
        if (KeptFolder(cli, folder, RealPath.Of(folder)) is { } kept)
            return new(new([new PathFailure(folder, $"it {kept}")], false, false), [], false);

        var wait = Deadline.After(limit);
        var deletion = FolderRemover.Delete(folder, Polite(wait, limit));

        if (deletion is { Unfinished: true, Failures.Count: 0 })
        {
            if (FinishInBackground(cli, folder) is not null)
                return new(deletion, [], true);

            deletion = deletion with { Failures = [new PathFailure(folder, TookLonger)] };
        }

        var holders = ProjectProcesses.Free(cli, deletion.Failures.Select(failure => failure.Path), stopBuildProcesses: false, deadline: wait).Holders;

        return new(deletion, holders, false);
    }

    private static Removal AfterAdministrator(CliServices cli, string folder, AdministratorDeletion deleted, FreedFiles inFolder)
    {
        if (Directory.Exists(folder) is false)
            return new(StepResult.Succeeded("Deleted the folder as administrator", deleted.InBackground ? InBackground : null));

        return deleted.InBackground || deleted.Deletion.OnlyEmptyFoldersLeft ? EmptyFoldersLeft(cli, folder, inFolder, deleted.InBackground) : FilesLeft(cli, deleted.Deletion.Failures, deleted.Holders) with { AsAdministrator = true };
    }

    private static Removal EmptyFoldersLeft(CliServices cli, string folder, FreedFiles freed, bool inBackground = false)
    {
        var terminalInFolder = OperatingSystem.IsWindows() && cli.Environment.IsWindows && FolderHolders.AncestorIsIn(folder);
        IReadOnlyList<string> inFolder = terminalInFolder ? [.. freed.Holders, "this terminal"] : freed.Holders;
        var stillIn = $"{Describe(inFolder)} {(inFolder.Count > 1 ? "are" : "is")} still in it";

        return new(StepResult.Warning("Deleted everything in the folder", inBackground ? $"{stillIn}; {InBackground}" : stillIn))
        {
            OnlyEmptyFoldersLeft = true,
            TerminalInFolder = terminalInFolder,
            Holders = inFolder,
            HasEngine = freed.HasEngine
        };
    }

    private static Removal FilesLeft(CliServices cli, IReadOnlyList<PathFailure> left, IReadOnlyList<string> holders)
    {
        foreach (var failure in left)
        {
            cli.Log.Write($"remove: {failure.Path}: {failure.Reason}");
        }

        var shown = string.Join('\n', left.Take(ShownFailures).Select(f => f.Path));
        var more = left.Count > ShownFailures ? $"\nand {left.Count - ShownFailures} more" : "";
        var inUseBy = new FreedFiles([], holders).InUseBy is { } inUse ? $"\n{inUse}" : "";

        return new(StepResult.Failed("Couldn't delete everything", $"{left.Count} item{(left.Count == 1 ? "" : "s")} left", hint: shown + more + inUseBy)) { Left = left, Holders = holders };
    }

    /// <summary>
    /// Moves the folder aside, to a hidden folder next to it with a name of bit's own, which is instant on the same drive, and
    /// starts deleting that in a process of its own that goes on after bit exits: rd on Windows, rm elsewhere. The name has only
    /// letters, digits, a dot and dashes, so cmd reads it as it is. While an app is in the folder, only what's in it can be moved,
    /// and the empty folder stays. Null when something is left in it, as while an app still holds one of its files.
    /// </summary>
    private static string? FinishInBackground(CliServices cli, string folder)
    {
        var parent = Path.GetDirectoryName(folder)!;
        var aside = Path.Combine(parent, $".bit-remove-{Guid.NewGuid().ToString("N")[..8]}");

        var isEmptied = MoveAside(cli, new DirectoryInfo(folder), aside, Deadline.After(MovingTime));

        if (Directory.Exists(aside) is false)
            return null;

        try
        {
            File.SetAttributes(aside, File.GetAttributes(aside) | FileAttributes.Hidden);
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
        }

        var name = Path.GetFileName(aside);
        var delete = cli.Environment.IsWindows
            ? new ProcessSpec { FileName = cli.Environment.GetVariable("ComSpec") ?? "cmd.exe", Arguments = ["/d", "/c", "rd", "/s", "/q", name], WorkingDirectory = parent }
            : new ProcessSpec { FileName = "rm", Arguments = ["-rf", "--", name], WorkingDirectory = parent };

        if (cli.Runner.StartDetached(delete) is false)
        {
            cli.Log.Write($"remove: couldn't start deleting {aside} in the background");
        }

        return isEmptied ? aside : null;
    }

    /// <summary>
    /// Whether no file is left in the folder. An app that is in a folder, unlike one that holds a file, keeps only that folder
    /// itself, so what's in it is moved instead, until the deadline.
    /// </summary>
    private static bool MoveAside(CliServices cli, DirectoryInfo folder, string aside, Deadline deadline)
    {
        try
        {
            folder.MoveTo(aside);
            return true;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            cli.Log.Write($"remove: couldn't move {folder.FullName} aside: {exp.Message}");
        }

        // What a link leads to isn't the folder's own
        if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint))
            return false;

        var isEmptied = true;

        try
        {
            foreach (var entry in folder.EnumerateFileSystemInfos().ToList())
            {
                if (deadline.IsOver)
                    return false;

                var target = Path.Combine(Directory.CreateDirectory(aside).FullName, entry.Name);
                isEmptied &= entry is DirectoryInfo directory ? MoveAside(cli, directory, target, deadline) : MoveAside(cli, (FileInfo)entry, target);
            }
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            cli.Log.Write($"remove: {folder.FullName}: {exp.Message}");
            return false;
        }

        if (isEmptied is false)
            return false;

        try
        {
            folder.Delete();
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            cli.Log.Write($"remove: {folder.FullName}: {exp.Message}");
        }

        return true;
    }

    private static bool MoveAside(CliServices cli, FileInfo file, string aside)
    {
        try
        {
            file.MoveTo(aside);
            return true;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            cli.Log.Write($"remove: couldn't move {file.FullName} aside: {exp.Message}");
            return false;
        }
    }

    private static string Describe(IReadOnlyList<string> holders) => holders.Count switch
    {
        0 => "an app",
        > ShownFailures => $"{string.Join(", ", holders.Take(ShownFailures))} and {holders.Count - ShownFailures} more",
        _ => string.Join(", ", holders)
    };

    private const string OwnFolder = "bit's own folder";

    private const string OwnDotnet = "the .NET that bit runs on";

    /// <summary>
    /// The folders bit remove never deletes and bit clean and bit rename leave alone, with the folders that hold one: a drive's root, the home folder and the account's own folders,
    /// the system's folders, and bit itself with the .NET it runs on, whose processes it would stop.
    /// </summary>
    /// <param name="isProject">A project can hold them, such as bit's own.</param>
    internal static string? KeptFolder(CliServices cli, string folder, string realFolder, bool isProject = false)
    {
        if (Path.GetDirectoryName(folder) is null || Path.GetDirectoryName(realFolder) is null)
            return "is a drive's root";

        // A folder at the top of the file system, like /usr or /home, and on macOS one in /private, where /tmp, /var and /etc lead.
        // A project in a container is often in one, like /app.
        if (isProject is false && OperatingSystem.IsWindows() is false && Path.GetDirectoryName(realFolder) is "/" or "/private")
            return "is a system folder";

        if (OperatingSystem.IsWindows() is false && Path.GetDirectoryName(realFolder) is "/mnt" or "/Volumes")
            return "is a drive's root";

        foreach (var (path, what) in KeptFolders(cli))
        {
            if (isProject && what is OwnFolder or OwnDotnet)
                continue;

            string kept;

            try
            {
                kept = RealPath.Of(path);
            }
            catch (Exception exp) when (exp is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
            {
                continue;
            }

            if (SamePath(kept, realFolder) || SamePath(kept, folder))
                return $"is {what}";

            if (ProjectProcesses.IsUnder(kept, realFolder) || ProjectProcesses.IsUnder(kept, folder))
                return $"holds {what}";
        }

        return null;
    }

    private static IEnumerable<(string Path, string What)> KeptFolders(CliServices cli)
    {
        const string home = "your home folder";
        const string account = "one of your account's own folders";
        const string system = "a system folder";

        yield return (cli.Environment.HomeDirectory, home);
        yield return (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), home);

        foreach (var name in new[] { "Desktop", "Documents", "Downloads", "Music", "Pictures", "Videos" })
        {
            yield return (Path.Combine(cli.Environment.HomeDirectory, name), account);
        }

        foreach (var special in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData })
        {
            yield return (Environment.GetFolderPath(special), account);
        }

        foreach (var special in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.System, Environment.SpecialFolder.SystemX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonProgramFiles, Environment.SpecialFolder.CommonProgramFilesX86, Environment.SpecialFolder.CommonApplicationData })
        {
            yield return (Environment.GetFolderPath(special), system);
        }

        foreach (var (variable, what) in new[] { ("APPDATA", account), ("LOCALAPPDATA", account), ("SystemRoot", system), ("ProgramFiles", system), ("ProgramFiles(x86)", system), ("ProgramW6432", system), ("ProgramData", system), ("DOTNET_ROOT", OwnDotnet) })
        {
            if (cli.Environment.IsWindows || variable is "DOTNET_ROOT")
            {
                yield return (cli.Environment.GetVariable(variable) ?? "", what);
            }
        }

        yield return (AppContext.BaseDirectory, OwnFolder);
        yield return (RuntimeEnvironment.GetRuntimeDirectory(), OwnDotnet);
    }

    private static async Task<string?> RepositoryOfTheCurrentFolderAsync(GitChecks git, string realFolder, CancellationToken cancellationToken)
    {
        var current = Path.TrimEndingDirectorySeparator(git.Cli.Environment.CurrentDirectory);

        if (Directory.Exists(current) is false)
            return null;

        var realCurrent = RealPath.Of(current);

        if (SamePath(realCurrent, realFolder) || ProjectProcesses.IsUnder(realCurrent, realFolder))
            return null;

        var common = await git.RunAsync(current, ["rev-parse", "--git-common-dir"], cancellationToken);

        if (common.Succeeded is false || common.OutputLines.FirstOrDefault() is not { Length: > 0 } line)
            return null;

        var repository = RealPath.Of(Path.GetFullPath(line.Trim(), current));

        return SamePath(repository, realFolder) || ProjectProcesses.IsUnder(repository, realFolder) ? current : null;
    }

    private static async Task<GitPlace?> FindGitAsync(GitChecks git, string folder, string realFolder, CancellationToken cancellationToken)
    {
        var place = await git.RunAsync(folder, ["rev-parse", "--show-toplevel", "--absolute-git-dir", "--git-common-dir"], cancellationToken);

        if (place.Succeeded is false || place.OutputLines.ToArray() is not [var topLevel, var gitDirectory, var commonDirectory])
            return null;

        try
        {
            var realTopLevel = RealPath.Of(Path.GetFullPath(topLevel.Trim(), folder));

            return new GitPlace(topLevel.Trim(), SamePath(realTopLevel, realFolder), RealPath.Of(Path.GetFullPath(gitDirectory.Trim(), folder)), RealPath.Of(Path.GetFullPath(commonDirectory.Trim(), folder)), realTopLevel);
        }
        catch (Exception exp) when (exp is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static async Task<List<string>> FindLossesAsync(GitChecks checks, string folder, GitPlace? git, bool deletesBranch, CancellationToken cancellationToken)
    {
        var losses = new List<string>();

        if (git is not { IsRoot: true } && WorkingTreesIn(folder) is { Count: > 0 } inside)
        {
            losses.Add($"It holds {(inside.Count == 1 ? "a git repository or worktree" : $"{inside.Count} git repositories or worktrees")}, which bit doesn't check: {Shown(inside)}.");
        }

        if (git is null)
            return losses;

        if (git.IsRoot && (git.HoldsRepository || git.IsLinkedWorktree))
        {
            await FindRepositoryLossesAsync(checks, folder, git, deletesBranch, losses, cancellationToken);
        }

        // Last, since it's the slowest, and the time for all of them is short
        var status = await checks.RunAsync(folder, ["status", "--porcelain", "--untracked-files=normal", "--", "."], cancellationToken);

        if (status.Succeeded && string.IsNullOrWhiteSpace(status.Output) is false)
        {
            losses.Insert(0, "It has changes that aren't committed.");
        }

        return losses;
    }

    private static List<string> WorkingTreesIn(string folder)
    {
        try
        {
            return [.. Directory.EnumerateDirectories(folder).Where(ProjectContext.IsWorkingTree).Select(child => Path.GetFileName(child)).Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static string Shown(IReadOnlyCollection<string> names) => string.Join(", ", names.Take(ShownFailures)) + (names.Count > ShownFailures ? $" and {names.Count - ShownFailures} more" : "");

    private static async Task FindRepositoryLossesAsync(GitChecks checks, string folder, GitPlace git, bool deletesBranch, List<string> losses, CancellationToken cancellationToken)
    {
        await FindBranchLossesAsync(checks, folder, git, deletesBranch, losses, cancellationToken);

        if (git.IsLinkedWorktree)
        {
            if (File.Exists(Path.Combine(git.GitDirectory, "locked")))
            {
                var reason = ReadLockReason(git);
                losses.Add($"It's a locked git worktree{(string.IsNullOrEmpty(reason) ? "" : $": {reason}")}.");
            }

            return;
        }

        var others = await checks.RunAsync(folder, ["rev-list", "--count", "--branches", "--not", "--remotes", "HEAD"], cancellationToken);

        if (others.Succeeded && int.TryParse(others.Output.Trim(), out var otherCount) && otherCount > 0)
        {
            losses.Add(otherCount == 1 ? "Other branches have 1 commit that isn't pushed." : $"Other branches have {otherCount} commits that aren't pushed.");
        }

        var stashes = await checks.RunAsync(folder, ["stash", "list"], cancellationToken);

        if (stashes.Succeeded && string.IsNullOrWhiteSpace(stashes.Output) is false)
        {
            losses.Add("Its repository has stashed changes.");
        }

        var worktrees = await checks.RunAsync(folder, ["worktree", "list", "--porcelain"], cancellationToken);
        List<string> linked = worktrees.Succeeded ? [.. Worktrees.Parse(worktrees.Output).Where(w => w is { IsMain: false, FolderIsGone: false }).Select(w => w.Folder)] : [];

        if (linked.Count > 0)
        {
            losses.Add(linked.Count == 1 ? $"Its repository has another worktree, {Shown(linked)}, which stops working without it." : $"Its repository has {linked.Count} other worktrees, {Shown(linked)}, which stop working without it.");
        }
    }

    private static async Task FindBranchLossesAsync(GitChecks checks, string folder, GitPlace git, bool deletesBranch, List<string> losses, CancellationToken cancellationToken)
    {
        var head = await checks.RunAsync(folder, ["symbolic-ref", "--quiet", "--short", "HEAD"], cancellationToken);

        if (head.Succeeded is false)
        {
            var loose = await checks.RunAsync(folder, ["rev-list", "--count", "HEAD", "--not", "--branches", "--tags", "--remotes"], cancellationToken);

            if (loose.Succeeded && int.TryParse(loose.Output.Trim(), out var looseCount) && looseCount > 0)
            {
                losses.Add(looseCount == 1 ? "Its HEAD is detached at 1 commit that no branch or tag has." : $"Its HEAD is detached at {looseCount} commits that no branch or tag has.");
            }

            return;
        }

        var branch = git.IsLinkedWorktree && head.OutputLines.FirstOrDefault() is { Length: > 0 } name ? $"Its branch {name}" : "Its branch";
        var stays = git.IsLinkedWorktree && deletesBranch is false ? $" The branch stays in the repository in {git.Repository}." : "";
        var ahead = await checks.RunAsync(folder, ["rev-list", "--count", "@{u}..HEAD"], cancellationToken);

        if (ahead.Succeeded is false)
        {
            ahead = await checks.RunAsync(folder, ["rev-list", "--count", "HEAD", "--not", "--remotes"], cancellationToken);
        }

        if (ahead.Succeeded && int.TryParse(ahead.Output.Trim(), out var count) && count > 0)
        {
            losses.Add((count == 1 ? $"{branch} has 1 commit that isn't pushed." : $"{branch} has {count} commits that aren't pushed.") + stays);
        }
    }

    private static string? ReadLockReason(GitPlace git)
    {
        try
        {
            return File.ReadAllText(Path.Combine(git.GitDirectory, "locked")).Trim();
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Takes a linked worktree whose folder is gone, or has no .git file left, off its repository's list of worktrees, so that its branch can be
    /// deleted or checked out elsewhere and its path used again. git worktree remove does it for a folder that's gone, and refuses one that's still
    /// there without a .git file, where git's own administrative folder for the worktree is deleted instead, the same way git worktree remove does it.
    /// git worktree prune isn't used: it would remove every other stale worktree of the repository too.
    /// </summary>
    private static async Task<StepResult> RemoveWorktreeAsync(CliServices cli, GitPlace git, Deadline wait, CancellationToken cancellationToken)
    {
        if (Directory.Exists(git.GitDirectory) is false)
            return StepResult.Succeeded("Removed it from its repository's worktrees", git.Repository);

        // With less than a second left, bit does what git worktree remove would at once
        if (wait.Left >= TimeSpan.FromSeconds(1))
        {
            var removed = await cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["worktree", "remove", "--force", "--force", git.RawTopLevel], WorkingDirectory = git.CommonDirectory, Timeout = wait.Left }, cancellationToken);
            cli.Log.Write($"git worktree remove: {removed.ExitCode} {removed.Output.Trim()}");
        }

        var worktrees = Path.Combine(git.CommonDirectory, "worktrees");

        if (Directory.Exists(git.GitDirectory) && SamePath(Path.GetDirectoryName(git.GitDirectory)!, worktrees))
        {
            // The worktree's own folder points back to the worktree's .git file. When it no longer points to this folder, or a .git file is
            // still where it points, the worktree was moved (git worktree move) while bit asked, to another folder or, where the file system
            // tells cases apart, to another case of this one, and the administrative folder is the moved worktree's, which stays.
            var now = WorktreeOf(git.GitDirectory);

            if (now is null || SamePath(now, git.TopLevel) is false || File.Exists(Path.Combine(now, ".git")))
                return StepResult.Warning("Left its repository's worktrees as they are", now is null ? $"{git.GitDirectory} doesn't say which folder it's for" : $"the worktree is in {now} now");

            FolderRemover.Delete(git.GitDirectory);

            try
            {
                if (Directory.Exists(worktrees) && Directory.EnumerateFileSystemEntries(worktrees).Any() is false)
                {
                    Directory.Delete(worktrees);
                }
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }

        return Directory.Exists(git.GitDirectory)
            ? StepResult.Warning("Couldn't remove it from its repository's worktrees", git.Repository, hint: $"Run this in {git.Repository}: git worktree remove {ProcessSpec.Quote(git.RawTopLevel)}")
            : StepResult.Succeeded("Removed it from its repository's worktrees", git.Repository);
    }

    /// <summary>The folder a worktree's administrative folder says the worktree is in, from its gitdir file, which git may write relative to it.</summary>
    private static string? WorktreeOf(string administrativeFolder)
    {
        try
        {
            var gitFile = File.ReadAllText(Path.Combine(administrativeFolder, "gitdir")).Trim();

            return gitFile.Length == 0 ? null : RealPath.Of(Path.GetDirectoryName(Path.GetFullPath(gitFile, administrativeFolder))!);
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>The git commands that check the folder before it's deleted, which end with their deadline: once it's over, they aren't run.</summary>
    private sealed class GitChecks(CliServices cli, Deadline deadline)
    {
        public CliServices Cli => cli;

        public bool TimedOut { get; private set; }

        public async Task<ProcessResult> RunAsync(string folder, string[] arguments, CancellationToken cancellationToken)
        {
            var result = deadline.IsOver
                ? new ProcessResult { ExitCode = -1, TimedOut = true }
                : await cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder, Timeout = deadline.Left }, cancellationToken);

            TimedOut |= result.TimedOut;
            return result;
        }
    }

    private static void WriteLosses(CliServices cli, IEnumerable<string> losses)
    {
        foreach (var loss in losses)
        {
            cli.Console.Warn(loss);
        }
    }

    private static void LeaveFolder(string folder)
    {
        try
        {
            var current = Path.TrimEndingDirectorySeparator(Environment.CurrentDirectory);

            if (string.Equals(current, folder, StringComparison.OrdinalIgnoreCase) || ProjectProcesses.IsUnder(current, folder))
            {
                Environment.CurrentDirectory = Path.GetDirectoryName(folder)!;
            }
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static bool SamePath(string path, string other) => string.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(other), StringComparison.OrdinalIgnoreCase);

    /// <param name="RawTopLevel">The worktree's folder the way git wrote it, for git's own commands.</param>
    /// <param name="IsRoot">The folder is the top level of its working tree, not a folder inside it.</param>
    private sealed record GitPlace(string RawTopLevel, bool IsRoot, string GitDirectory, string CommonDirectory, string TopLevel)
    {
        public bool IsLinkedWorktree => SamePath(GitDirectory, CommonDirectory) is false;

        /// <summary>The repository is in the folder, so deleting it loses every branch and stash, not only what's in the working tree.</summary>
        public bool HoldsRepository => IsRoot && Directory.Exists(CommonDirectory) && (SamePath(CommonDirectory, TopLevel) || ProjectProcesses.IsUnder(CommonDirectory, TopLevel));

        public string Repository => Path.GetFileName(CommonDirectory) is ".git" ? Path.GetDirectoryName(CommonDirectory)! : CommonDirectory;
    }
}
