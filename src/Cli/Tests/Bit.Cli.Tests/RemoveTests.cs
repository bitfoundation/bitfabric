using System.Diagnostics;
using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Bit.Cli.Commands;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class RemoveTests
{
    private const string TerminalFolderVariable = "BIT_CLI_TESTS_TERMINAL_FOLDER";

    [TestMethod]
    public async Task Remove_Should_ChangeNothingWhenTheAnswerIsNo()
    {
        var prompter = new ScriptedPrompter().On("Delete", false);
        using var host = new TestHost(HostOs.Linux, prompter: prompter);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        Assert.AreEqual(0, await host.RunAsync("remove", folder));

        StringAssert.Contains(prompter.Prompts.Single().Question, folder);
        Assert.AreEqual("no", prompter.Prompts.Single().Preselected.Single());
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Contoso.Web.slnf")));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "dotnet"));
    }

    [TestMethod]
    public async Task Remove_Should_NeedYesWithoutATerminal()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", folder));

        StringAssert.Contains(host.FlatOutput, "Pass --yes");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Contoso.Web.slnf")));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "dotnet"));
    }

    [TestMethod]
    public async Task Remove_Should_DeleteEverythingWithYes()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));
        Assert.IsTrue(Directory.Exists(host.WorkingDirectory));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "dotnet" && c.Arguments.FirstOrDefault() is "build-server"));
    }

    [TestMethod]
    public async Task Remove_Should_SayWhatWouldBeLost()
    {
        var prompter = new ScriptedPrompter().On("Delete", false);
        using var host = new TestHost(HostOs.Linux, prompter: prompter);
        var folder = CreateProject(host);
        InARepository(host, folder);
        host.Runner.On("git", "status --porcelain", 0, "?? notes.txt\n");
        host.Runner.On("git", "rev-list --count @{u}", 0, "2\n");

        Assert.AreEqual(0, await host.RunAsync("remove", folder));
        Assert.HasCount(3, Lines(prompter.Prompts[^1].Question), "Uncommitted changes and unpushed commits, then the question.");
        StringAssert.Contains(prompter.Prompts[^1].Question, "2 commits");

        host.Runner.On("git", "status --porcelain", 0, "");
        host.Runner.On("git", "rev-list --count @{u}", 128, "fatal: no upstream configured for branch 'develop'");
        host.Runner.On("git", "rev-list --count HEAD --not --remotes", 0, "3\n");

        Assert.AreEqual(0, await host.RunAsync("remove", folder));
        Assert.HasCount(2, Lines(prompter.Prompts[^1].Question), "The commits of a branch with no upstream, then the question.");
        StringAssert.Contains(prompter.Prompts[^1].Question, "3 commits");

        foreach (var file in Directory.EnumerateFiles(Path.Combine(folder, ".git"), "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(Path.Combine(folder, ".git"), recursive: true);
        host.Runner.Calls.Clear();

        Assert.AreEqual(0, await host.RunAsync("remove", folder));
        Assert.HasCount(1, Lines(prompter.Prompts[^1].Question), "Without git, nothing to warn about.");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "rev-list"));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Contoso.Web.slnf")));
    }

    [TestMethod]
    public async Task Remove_Should_SayWhatOtherBranchesAndStashesWouldLose()
    {
        var prompter = new ScriptedPrompter().On("Delete", false);
        using var host = new TestHost(HostOs.Linux, prompter: prompter);
        var folder = CreateProject(host);
        var cart = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso-cart")).FullName;
        InARepository(host, folder);
        host.Runner.On("git", "rev-list --count @{u}", 0, "0\n");
        host.Runner.On("git", "rev-list --count --branches", 0, "3\n");
        host.Runner.On("git", "stash list", 0, "stash@{0}: WIP on develop: 1a2b3c4 Add the cart\n");
        host.Runner.On("git", "worktree list --porcelain", 0, $"""
            worktree {folder.Replace('\\', '/')}
            HEAD 1a2b3c4d
            branch refs/heads/develop

            worktree {cart.Replace('\\', '/')}
            HEAD 5e6f7a8b
            branch refs/heads/cart

            worktree {Path.Combine(host.WorkingDirectory, "Contoso-gone").Replace('\\', '/')}
            HEAD 9c0d1e2f
            branch refs/heads/gone
            prunable gitdir file points to non-existent location

            worktree {Path.Combine(host.WorkingDirectory, "Contoso-unplugged").Replace('\\', '/')}
            HEAD 2b3c4d5e
            branch refs/heads/unplugged
            locked

            """);

        Assert.AreEqual(0, await host.RunAsync("remove", folder));

        var question = prompter.Prompts.Single().Question;
        Assert.HasCount(4, Lines(question), "Other branches' commits, the stash and the other worktree, then the question.");
        StringAssert.Contains(question, "3 commits");
        StringAssert.Contains(question, cart);
        Assert.DoesNotContain("Contoso-gone", question, "A worktree git can prune loses nothing.");
        Assert.DoesNotContain("Contoso-unplugged", question, "Nor does one whose folder isn't there.");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Contoso.Web.slnf")));
    }

    [TestMethod]
    public async Task Remove_Should_DeleteAnyFolder()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = Path.Combine(host.WorkingDirectory, "notes");
        Write(Path.Combine(folder, "2026", "11", "meeting.md"), "# Meeting");
        ReadOnly(Path.Combine(folder, "read-only.txt"), "x");
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));
        Assert.IsTrue(Directory.Exists(host.WorkingDirectory));
    }

    [TestMethod]
    public async Task Remove_Should_NeedAFolderThatExists()
    {
        using var host = new TestHost(HostOs.Linux);
        var file = Path.Combine(host.WorkingDirectory, "notes.txt");
        File.WriteAllText(file, "x");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", file, "--yes"));
        Assert.IsTrue(File.Exists(file));

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", Path.Combine(host.WorkingDirectory, "missing"), "--yes"));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    [DataRow("home")]
    [DataRow("above home")]
    [DataRow("drive")]
    [DataRow("documents")]
    [DataRow("program files")]
    [DataRow("above program files")]
    [DataRow("bit")]
    [DataRow("unix top level")]
    [DataRow("documents through links")]
    public async Task Remove_Should_KeepTheFoldersItMustNeverDelete(string which)
    {
        if (which is "unix top level" && OperatingSystem.IsWindows())
            return;

        var system = Directory.CreateTempSubdirectory("bit-cli-tests-system-").FullName;

        try
        {
            var programFiles = Path.Combine(system, "Program Files");
            using var host = new TestHost(HostOs.Windows, variables: new Dictionary<string, string> { ["ProgramFiles"] = programFiles });

            var folder = which switch
            {
                "home" => host.Home,
                "above home" => host.Root,
                "drive" => Path.GetPathRoot(host.Root)!,
                "documents" => Directory.CreateDirectory(Path.Combine(host.Home, "Documents")).FullName,
                "program files" => Directory.CreateDirectory(programFiles).FullName,
                "above program files" => Directory.CreateDirectory(programFiles).Parent!.FullName,
                "bit" => AppContext.BaseDirectory,
                "documents through links" => ThroughLinks(host, system),
                _ => "/usr"
            };

            // Without --yes, so that nothing would be deleted even if the folder weren't kept.
            Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", folder));

            StringAssert.Contains(host.FlatOutput, "won't delete it", "Refused for what the folder is, not only for the missing --yes.");
            Assert.IsTrue(Directory.Exists(folder));
            Assert.IsEmpty(host.Runner.Calls);
        }
        finally
        {
            Directory.Delete(system, recursive: true);
        }
    }

    [TestMethod]
    public async Task Remove_Should_KeepTheRepositoryOfTheFolderItRunsIn()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse --git-common-dir", 0, $"{folder.Replace('\\', '/')}/.git\n");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", folder, "--yes"));

        Assert.IsTrue(File.Exists(Path.Combine(folder, "Contoso.Web.slnf")));
    }

    [TestMethod]
    public async Task Remove_Should_RemoveALinkedWorktreeFromItsRepository()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, worktrees) = await CreateRepositoryAsync(host, "feature", "kept", "stale");
        var feature = worktrees[0];
        Write(Path.Combine(feature, "notes.txt"), "not committed");
        ReadOnly(Path.Combine(feature, "bin", "Contoso.dll"), "x");
        await GitAsync(main, "worktree", "lock", "--reason", "on a removable drive", feature);
        Directory.Delete(worktrees[2], recursive: true);

        Assert.AreEqual(0, await host.RunAsync("remove", feature, "--yes"), host.Output);

        Assert.IsFalse(Directory.Exists(feature));
        CollectionAssert.AreEquivalent(new[] { "main", "kept", "stale" }, await WorktreesAsync(main), "Only the removed worktree leaves the list: the stale one someone else left stays.");
        await GitAsync(main, "branch", "-D", "feature");
    }

    [TestMethod]
    public async Task Remove_Should_SayWhatAWorktreeLeavesUnpushed()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        var prompter = new ScriptedPrompter().On("Delete", false);
        using var host = new TestHost(variables: GitIdentity.RealPath(), prompter: prompter, realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, worktrees) = await CreateRepositoryAsync(host, "local");
        var ahead = Path.Combine(host.Root, "ahead");
        await GitAsync(main, "worktree", "add", "--track", "-b", "ahead", ahead, "origin/main");
        Write(Path.Combine(ahead, "cart.md"), "# Cart");
        await GitAsync(ahead, "add", ".");
        await GitAsync(ahead, "commit", "-m", "Add the cart");

        Assert.AreEqual(0, await host.RunAsync("remove", ahead), host.Output);

        var question = prompter.Prompts[^1].Question;
        Assert.HasCount(2, Lines(question), "The unpushed commit, then the question.");
        StringAssert.Contains(Lines(question)[0], "ahead");
        StringAssert.Contains(Lines(question)[0], "1 commit");

        Assert.AreEqual(0, await host.RunAsync("remove", worktrees[0]), host.Output);

        question = prompter.Prompts[^1].Question;
        Assert.HasCount(1, Lines(question), "A new branch without commits loses nothing.");

        await GitAsync(worktrees[0], "commit", "--allow-empty", "-m", "Local work");
        Assert.AreEqual(0, await host.RunAsync("remove", worktrees[0]), host.Output);

        question = prompter.Prompts[^1].Question;
        Assert.HasCount(2, Lines(question), "The commit no remote has, then the question.");
        StringAssert.Contains(Lines(question)[0], "local");
        StringAssert.Contains(Lines(question)[0], "1 commit");

        Assert.IsTrue(Directory.Exists(ahead));
        Assert.IsTrue(Directory.Exists(worktrees[0]));
        CollectionAssert.AreEquivalent(new[] { "main", "local", "ahead" }, await WorktreesAsync(main));
    }

    [TestMethod]
    public async Task Remove_Should_KeepTheMainWorktreeOfTheWorktreeItRunsIn()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, _) = await CreateRepositoryAsync(host);
        await GitAsync(main, "worktree", "add", "-b", "work", host.WorkingDirectory);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", main, "--yes"));

        Assert.IsTrue(File.Exists(Path.Combine(main, "README.md")));
        CollectionAssert.AreEquivalent(new[] { "main", "work" }, await WorktreesAsync(main));
    }

    [TestMethod]
    public async Task Remove_Should_RemoveAWorktreeWhoseFolderATerminalKeeps()
    {
        if (OperatingSystem.IsWindows() is false || await GitIdentity.GitAvailableAsync() is false)
            return;

        var variables = GitIdentity.RealPath();
        variables[RemoveCommand.WaitLimitVariable] = "5";
        using var host = new TestHost(HostOs.Windows, variables: variables, realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, worktrees) = await CreateRepositoryAsync(host, "feature");

        using var terminal = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe")) { WorkingDirectory = worktrees[0], UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", worktrees[0], "--yes"), host.Output);

            Assert.IsFalse(Directory.Exists(worktrees[0]));
            Assert.IsTrue(terminal.WaitForExit(TimeSpan.FromSeconds(10)));
            StringAssert.Contains(host.FlatOutput, $"after stopping cmd ({terminal.Id})");
            CollectionAssert.AreEqual(new[] { "main" }, await WorktreesAsync(main));
        }
        finally
        {
            Stop(terminal);
        }
    }

    [TestMethod]
    [DataRow("wslhost", "after the next restart")]
    [DataRow("claude", "Close it, then delete the folder.")]
    public async Task Remove_Should_RemoveAWorktreeWithoutStoppingAnAppThatServesMoreThanIt(string name, string advice)
    {
        if (OperatingSystem.IsWindows() is false || await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(HostOs.Windows, variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, worktrees) = await CreateRepositoryAsync(host, "feature");

        using var app = StartIn(host, name, worktrees[0]);

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", worktrees[0], "--yes"), host.Output);

            Assert.IsFalse(app.HasExited, "More than the folder's own work stops with it.");
            Assert.IsEmpty(Directory.EnumerateFileSystemEntries(worktrees[0]));
            StringAssert.Contains(host.FlatOutput, $"stays, empty, while {name} ({app.Id}) is in it");
            StringAssert.Contains(host.FlatOutput, advice);
            CollectionAssert.AreEqual(new[] { "main" }, await WorktreesAsync(main));
            var deleting = double.Parse(Regex.Match(host.FlatOutput, @"Deleted everything in the folder .*? (\d+\D\d)s").Groups[1].Value, CultureInfo.CurrentCulture);
            Assert.IsLessThan(3, deleting, "bit waited for an app it was going to leave in the folder.");
        }
        finally
        {
            Stop(app);
        }
    }

    [TestMethod]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public async Task Remove_Should_NotStopABrowserThatABuildOpened()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        // dotnet watch opens the browser in its own folder
        using var watch = StartIn(host, "dotnet", folder, $"/c \"\"{CopyShell(host, "firefox")}\"\"");
        using var browser = await ChildOfAsync(watch, "firefox");

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsTrue(watch.WaitForExit(TimeSpan.FromSeconds(10)));
            Assert.IsFalse(browser.HasExited, "Every tab closes with it.");
            Assert.IsEmpty(Directory.EnumerateFileSystemEntries(folder));
        }
        finally
        {
            Stop(browser);
            Stop(watch);
        }
    }

    [TestMethod]
    public async Task Remove_Should_NameWhatTheContainersRunOn_WhenItHoldsAFile()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, variables: new Dictionary<string, string> { [RemoveCommand.WaitLimitVariable] = "1" });
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var held = Path.Combine(folder, "data.db");

        using var engine = HoldFile(CopyShell(host, "com.docker.backend"), held);

        try
        {
            Assert.AreEqual(1, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsFalse(engine.HasExited, "Every container stops with it.");
            Assert.IsTrue(File.Exists(held));
            StringAssert.Contains(host.FlatOutput, $"In use by com.docker.backend ({engine.Id})");
        }
        finally
        {
            Stop(engine);
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("src/Client")]
    public async Task Remove_Should_LeaveWhatItHasNoTimeForToTheBackground_WhileWslIsInTheFolder(string subfolder)
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, variables: new Dictionary<string, string> { [RemoveCommand.WaitLimitVariable] = "0" });
        var folder = CreateProject(host);

        using var wsl = StartIn(host, "wslhost", Path.Combine(folder, subfolder));

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsFalse(wsl.HasExited);
            Assert.IsEmpty(Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories));

            var delete = host.Runner.Detached.Single();
            var aside = Path.Combine(delete.WorkingDirectory!, delete.Arguments[^1]);
            Assert.IsTrue(File.Exists(Path.Combine(aside, "Contoso.slnx")), "The fake runner deletes nothing, so the files are where bit moved them.");
            Assert.IsTrue(File.Exists(Path.Combine(aside, "src", "Client", "Contoso.Client.Core", "Program.cs")));
        }
        finally
        {
            Stop(wsl);
        }
    }

    [TestMethod]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public async Task Remove_Should_SayThatSomeOfItIsLeft_WhenItCantMoveAFolderOutOfTheOneWslIsIn()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, variables: new Dictionary<string, string> { [RemoveCommand.WaitLimitVariable] = "0" });
        var folder = CreateProject(host);
        var kept = Path.Combine(folder, "src");

        using var wsl = StartIn(host, "wslhost", folder);

        try
        {
            using (new Denied(folder, FileSystemRights.DeleteSubdirectoriesAndFiles))
            using (new Denied(kept, FileSystemRights.Delete | FileSystemRights.ListDirectory))
            {
                Assert.AreEqual(1, await host.RunAsync("remove", folder, "--yes"), host.Output);
            }

            Assert.IsTrue(File.Exists(Path.Combine(kept, "Client", "Contoso.Client.Core", "Program.cs")));
        }
        finally
        {
            Stop(wsl);
        }
    }

    [TestMethod]
    public async Task Remove_Should_StopATerminalThatStaysInTheFolderOnceItsDoneWaiting()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, variables: new Dictionary<string, string> { [RemoveCommand.WaitLimitVariable] = "5" });
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        using var terminal = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe")) { WorkingDirectory = folder, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsFalse(Directory.Exists(folder));
            Assert.IsTrue(terminal.WaitForExit(TimeSpan.FromSeconds(10)));
            StringAssert.Contains(host.FlatOutput, $"after stopping cmd ({terminal.Id})");
            Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(3.9), stopwatch.Elapsed, "bit stopped the terminal before it was done waiting for it to leave.");
        }
        finally
        {
            Stop(terminal);
        }
    }

    [TestMethod]
    public async Task Remove_Should_StopTheBuildProcessThatIsInTheFolder()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var buildProcess = Path.Combine(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "sdk")).FullName, "MSBuild.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), buildProcess);

        using var node = Process.Start(new ProcessStartInfo(buildProcess) { WorkingDirectory = folder, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsFalse(Directory.Exists(folder));
            Assert.IsTrue(node.WaitForExit(TimeSpan.FromSeconds(10)));
            StringAssert.Contains(host.FlatOutput, $"Stopped MSBuild process {node.Id}");
        }
        finally
        {
            Stop(node);
        }
    }

    [TestMethod]
    public async Task Remove_Should_DeleteTheFolderOnceTheAppInItLeaves()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        var prompter = new ScriptedPrompter().On("Delete", true);
        using var host = new TestHost(HostOs.Windows, prompter: prompter);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        using var terminal = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe")) { WorkingDirectory = folder, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        var leaving = Task.Run(async () =>
        {
            while (File.Exists(Path.Combine(folder, "Contoso.Web.slnf")))
            {
                await Task.Delay(100);
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
            Stop(terminal);
        });

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder), host.Output);
            await leaving;

            Assert.IsFalse(Directory.Exists(folder));
        }
        finally
        {
            Stop(terminal);
        }
    }

    [TestMethod]
    public async Task Remove_Should_NotWaitForTheTerminalItRunsIn()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        if (Environment.GetEnvironmentVariable(TerminalFolderVariable) is { Length: > 0 } folder)
        {
            using var inTerminal = new TestHost(HostOs.Windows, prompter: new ScriptedPrompter());
            inTerminal.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

            Assert.AreEqual(0, await inTerminal.RunAsync("remove", folder, "--yes"), inTerminal.Output);
            StringAssert.Contains(inTerminal.FlatOutput, $"cd {ProcessSpec.ShellQuote(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(folder))!, HostOs.Windows)}");
            return;
        }

        using var host = new TestHost(HostOs.Windows);
        var project = CreateProject(host);
        var tests = Path.ChangeExtension(typeof(RemoveTests).Assembly.Location, ".exe");

        using var terminal = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/c cd /d \"{project}\" && \"{tests}\" --filter FullyQualifiedName~{nameof(Remove_Should_NotWaitForTheTerminalItRunsIn)}")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
            Environment = { [TerminalFolderVariable] = project }
        })!;

        var output = terminal.StandardOutput.ReadToEndAsync();

        try
        {
            Assert.IsTrue(terminal.WaitForExit(TimeSpan.FromMinutes(1)), "bit remove still waits for the terminal it runs in.");
            Assert.AreEqual(0, terminal.ExitCode, await output);
            Assert.IsEmpty(Directory.EnumerateFileSystemEntries(project));
        }
        finally
        {
            if (terminal.HasExited is false)
            {
                terminal.Kill(entireProcessTree: true);
                terminal.WaitForExit();
            }
        }
    }

    [TestMethod]
    [DataRow("dotnet")]
    [DataRow("XamlCompiler")]
    public async Task Remove_Should_StopOnlyTheBuildProcessThatHoldsAFile(string name)
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var buildProcess = Path.Combine(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "sdk")).FullName, $"{name}.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), buildProcess);

        using var holder = HoldFile(buildProcess, Path.Combine(folder, "src", "Client", "Contoso.Client.Core", "obj", "held.txt"));

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsFalse(Directory.Exists(folder));
            Assert.IsTrue(holder.WaitForExit(TimeSpan.FromSeconds(10)));
            StringAssert.Contains(host.FlatOutput, $"Stopped {name} process {holder.Id}");
        }
        finally
        {
            Stop(holder);
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task Remove_Should_StopWhatABuildStartedWhenItHoldsAFile(int depth)
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var buildProcess = Path.Combine(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "sdk")).FullName, "dotnet.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), buildProcess);

        using var build = HoldFile(buildProcess, Path.Combine(folder, "src", "Client", "Contoso.Client.Core", "bin", "Contoso.Client.Core.dll"), depth);

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsFalse(Directory.Exists(folder));
            Assert.IsTrue(build.WaitForExit(TimeSpan.FromSeconds(10)));
            StringAssert.Contains(host.FlatOutput, "after stopping cmd (");
        }
        finally
        {
            Stop(build);
        }
    }

    [TestMethod]
    public async Task Remove_Should_StopTheAppsThatStillHoldAFileOnceItsDoneWaiting()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, variables: new Dictionary<string, string> { [RemoveCommand.WaitLimitVariable] = "5" });
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var held = Path.Combine(folder, "src", "Client", "Contoso.Client.Core", "held.txt");

        using var holder = HoldFile(Path.Combine(Environment.SystemDirectory, "cmd.exe"), held);
        // One bit leaves alone when it is only in the folder.
        using var browser = HoldFile(CopyShell(host, "firefox"), Path.Combine(folder, "download.zip"), folder: folder);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsFalse(Directory.Exists(folder));
            Assert.IsTrue(holder.WaitForExit(TimeSpan.FromSeconds(10)));
            StringAssert.Contains(host.FlatOutput, $"cmd ({holder.Id})");
            StringAssert.Contains(host.FlatOutput, $"firefox ({browser.Id})");
            Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(3.9), stopwatch.Elapsed, "bit stopped an app before it was done waiting for it to let go.");
        }
        finally
        {
            Stop(browser);
            Stop(holder);
        }
    }

    [TestMethod]
    public async Task Remove_Should_NeverWaitMoreThanTenSeconds()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        InARepository(host, folder);
        host.Runner.OnAsync("git", "status", async (spec, cancellationToken) =>
        {
            // git hangs, as on a network drive that doesn't answer, until bit's timeout stops it
            await Task.Delay(spec.Timeout ?? TimeSpan.FromMinutes(5), cancellationToken);
            return new ProcessResult { ExitCode = -1, TimedOut = true };
        });

        var held = Path.Combine(folder, "src", "Client", "Contoso.Client.Core", "held.txt");
        using var holder = HoldFile(Path.Combine(Environment.SystemDirectory, "cmd.exe"), held);
        using var terminal = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe")) { WorkingDirectory = Path.GetDirectoryName(held)!, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);
            stopwatch.Stop();

            Assert.IsFalse(Directory.Exists(folder));
            StringAssert.Contains(host.FlatOutput, "git didn't answer in time");
            StringAssert.Contains(host.FlatOutput, $"cmd ({holder.Id})");
            StringAssert.Contains(host.FlatOutput, $"cmd ({terminal.Id})");
            Assert.IsLessThan(TimeSpan.FromSeconds(12), stopwatch.Elapsed, "bit remove waited more than 10 seconds, with some time for itself.");
        }
        finally
        {
            Stop(holder);
            Stop(terminal);
        }
    }

    [TestMethod]
    [DataRow(HostOs.Windows)]
    [DataRow(HostOs.Linux)]
    public async Task Remove_Should_LeaveWhatItHasNoTimeForToTheBackground(HostOs os)
    {
        // No time at all: the folder is moved aside at once, and deleted by a process of its own
        using var host = new TestHost(os, variables: new Dictionary<string, string> { [RemoveCommand.WaitLimitVariable] = "0" });
        var folder = CreateProject(host);

        Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));
        Assert.IsEmpty(host.Runner.Calls, "With no time, bit runs no git.");

        var delete = host.Runner.Detached.Single();
        var aside = Path.Combine(delete.WorkingDirectory!, delete.Arguments[^1]);
        Assert.IsTrue(File.Exists(Path.Combine(aside, "Contoso.slnx")), "The fake runner deletes nothing, so the folder is where bit moved it.");
    }

    [TestMethod]
    public async Task Remove_Should_DeleteWhatItMovedAsideInTheBackground()
    {
        using var host = new TestHost(variables: new Dictionary<string, string>(GitIdentity.RealPath()) { [RemoveCommand.WaitLimitVariable] = "0" }, realProcesses: true);
        var folder = CreateProject(host);

        Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));

        for (var i = 0; i < 100 && Directory.EnumerateDirectories(host.WorkingDirectory, ".bit-remove-*").Any(); i++)
        {
            await Task.Delay(100);
        }

        Assert.IsEmpty(Directory.EnumerateDirectories(host.WorkingDirectory, ".bit-remove-*"), "The background deletion left the folder behind.");
    }

    [TestMethod]
    public async Task Remove_Should_StopWhatRunsTheProjectFromItsCommandLineOrItsFolder()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var sdk = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "sdk")).FullName;
        var appHost = Directory.CreateDirectory(Path.Combine(folder, "src", "Server", "Contoso.Server.AppHost")).FullName;
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), Path.Combine(sdk, "aspire.exe"));
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), Path.Combine(sdk, "dotnet.exe"));

        using var aspire = Process.Start(new ProcessStartInfo(Path.Combine(sdk, "aspire.exe"), $"/k rem run --apphost \"{Path.Combine(appHost, "Contoso.Server.AppHost.csproj")}\"") { WorkingDirectory = host.WorkingDirectory, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        using var watch = Process.Start(new ProcessStartInfo(Path.Combine(sdk, "dotnet.exe"), "/k rem watch") { WorkingDirectory = appHost, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        try
        {
            Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

            Assert.IsFalse(Directory.Exists(folder));
            Assert.IsTrue(aspire.WaitForExit(TimeSpan.FromSeconds(10)));
            Assert.IsTrue(watch.WaitForExit(TimeSpan.FromSeconds(10)));
            StringAssert.Contains(host.FlatOutput, $"Stopped aspire process {aspire.Id}");
            StringAssert.Contains(host.FlatOutput, $"Stopped dotnet process {watch.Id}");
        }
        finally
        {
            Stop(aspire);
            Stop(watch);
        }
    }

    [TestMethod]
    public async Task Remove_Should_DeleteAFileWhoseNameWindowsReadsAsADevice()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var knownHosts = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "src", "Tests", "bin", "Debug", "net10.0")).FullName, "NUL");
        File.WriteAllText($@"\\?\{knownHosts}", "[127.0.0.1]:52045 ssh-ed25519 AAAA");

        Assert.AreEqual(0, await host.RunAsync("remove", folder, "--yes"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));
    }

    [TestMethod]
    [DataRow("remove", "--yes")]
    [DataRow("remove", "", "--yes")]
    [DataRow("remove", "")]
    public async Task Remove_Should_NeedTheFoldersNameWithYes(params string[] arguments)
    {
        // An empty name is a script's variable that isn't set: bit remove "$FOLDER" --yes
        using var host = new TestHost(HostOs.Linux, prompter: new ScriptedPrompter().On("Delete", true));
        var file = Path.Combine(host.WorkingDirectory, "notes.txt");
        File.WriteAllText(file, "x");
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync(arguments), host.Output);

        Assert.IsTrue(File.Exists(file), "It deleted the current folder.");
    }

    [TestMethod]
    public async Task Remove_Should_NameTheRepositoriesInTheFolder()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = Path.Combine(host.WorkingDirectory, "Contoso.Worktrees");
        Write(Path.Combine(folder, "cart", ".git"), "gitdir: ../../Contoso/.git/worktrees/cart");
        Write(Path.Combine(folder, "orders", ".git"), "gitdir: ../../Contoso/.git/worktrees/orders");
        Write(Path.Combine(folder, "notes", "todo.md"), "");
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", folder));

        StringAssert.Contains(host.FlatOutput, "cart, orders");
    }

    [TestMethod]
    public async Task Remove_Should_SayThatItCouldntCheck_WhenGitRefusesTheRepository()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: detected dubious ownership in repository at '/work/Contoso'");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", folder));

        StringAssert.Contains(host.FlatOutput, "bit couldn't check everything deleting it would lose");
    }

    [TestMethod]
    public async Task Remove_Should_SeeANewFile_WhenGitIsSetToHideThem()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, _) = await CreateRepositoryAsync(host);
        await GitAsync(main, "config", "status.showUntrackedFiles", "no");
        Write(Path.Combine(main, "cart.md"), "# Cart");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("remove", main), host.Output);

        StringAssert.Contains(host.FlatOutput, "changes that aren't committed");
    }

    [TestMethod]
    public async Task Remove_Should_SayThatTheFilesGitIgnoresGoToo()
    {
        var prompter = new ScriptedPrompter().On("Delete", false);
        using var host = new TestHost(HostOs.Linux, prompter: prompter);
        var folder = CreateProject(host);
        InARepository(host, folder);
        host.Runner.On("git", "rev-list", 0, "0\n");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("remove", folder));

        StringAssert.Contains(prompter.Prompts.Single().Question, "git ignores");

        using var unattended = new TestHost(HostOs.Linux);
        folder = CreateProject(unattended);
        InARepository(unattended, folder);

        Assert.AreEqual(CliApp.ExitUsage, await unattended.RunAsync("remove", folder));

        StringAssert.Contains(unattended.FlatOutput, "git ignores");
    }

    [TestMethod]
    public async Task Remove_Should_NameTheStash_WhenGitStatusIsSlow()
    {
        var prompter = new ScriptedPrompter().On("Delete", false);
        using var host = new TestHost(HostOs.Linux, prompter: prompter, variables: new Dictionary<string, string> { [RemoveCommand.WaitLimitVariable] = "2" });
        var folder = CreateProject(host);
        InARepository(host, folder);
        host.Runner.On("git", "rev-list", 0, "0\n");
        host.Runner.On("git", "stash list", 0, "stash@{0}: WIP on develop\n");
        host.Runner.OnAsync("git", "status --porcelain", async (spec, token) =>
        {
            await Task.Delay(spec.Timeout!.Value, token);
            return new ProcessResult { ExitCode = -1, TimedOut = true };
        });

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("remove", folder));

        StringAssert.Contains(prompter.Prompts.Single().Question, "stashed changes");
        StringAssert.Contains(prompter.Prompts.Single().Question, "couldn't check everything");
    }

    [TestMethod]
    public void Remove_Should_KeepAMountedDrive()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var host = new TestHost();

        foreach (var drive in new[] { "/mnt/c", "/Volumes/Backup" })
        {
            Assert.IsNotNull(RemoveCommand.KeptFolder(host.Services, drive, drive), drive);
        }

        Assert.IsNotNull(RemoveCommand.KeptFolder(host.Services, "/app", "/app"));
        Assert.IsNull(RemoveCommand.KeptFolder(host.Services, "/app", "/app", isProject: true));
    }

    [TestMethod]
    public void FolderRemover_Should_StopWhenItsCanceled()
    {
        using var host = new TestHost();
        var folder = CreateFiles(host, 10);

        Assert.ThrowsExactly<OperationCanceledException>(() => FolderRemover.Delete(folder, null, new CancellationToken(canceled: true)));

        Assert.HasCount(10, Directory.GetFiles(folder));
    }

    /// <summary>
    /// The home folder's Documents, through a link whose target is itself through a link: links/view leads to links/parents/home, and links/parents to the folder that holds home.
    /// </summary>
    private static string ThroughLinks(TestHost host, string links)
    {
        Directory.CreateDirectory(Path.Combine(host.Home, "Documents"));
        var parents = Path.Combine(links, "parents");
        var view = Path.Combine(links, "view");

        Link(parents, host.Root);
        Link(view, Path.Combine(parents, Path.GetFileName(host.Home)));

        return Path.Combine(view, "Documents");
    }

    private static void Link(string link, string target)
    {
        if (OperatingSystem.IsWindows() is false)
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        using var junction = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/c mklink /J \"{link}\" \"{target}\"") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true })!;
        junction.StandardOutput.ReadToEnd();
        junction.WaitForExit();
        Assert.AreEqual(0, junction.ExitCode, $"mklink /J {link} {target}");
    }

    private static string[] Lines(string question) => question.Split('\n');

    [TestMethod]
    [DataRow(true, 1, DisplayName = "the user declines")]
    [DataRow(false, 0, DisplayName = "no terminal to ask in")]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public async Task Remove_Should_SayThatTheFolderNeedsAdministratorRights_WhenItGetsNone(bool terminal, int timesAsked)
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, prompter: terminal ? new ScriptedPrompter() : null);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var folder = CreateFiles(host, 20);
        var asked = 0;

        host.Services.StartAdministrator = _ =>
        {
            asked++;
            return Task.FromResult<(Bit.Cli.Tools.AdministratorSession?, bool)>((null, true));
        };

        using (new OnlyAdministratorsDelete(folder))
        {
            Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("remove", folder, "--yes"), host.Output);
        }

        Assert.AreEqual(timesAsked, asked);
        StringAssert.Contains(host.FlatOutput, "This folder needs administrator rights");
        Assert.IsFalse(host.FlatOutput.Contains("Close the app", StringComparison.Ordinal), "No app uses the files: " + host.Output);
    }

    [TestMethod]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public async Task Remove_Should_DeleteTheFolderAsAdministrator_OnceWindowsGivesThePermission()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, prompter: new ScriptedPrompter());
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var folder = CreateFiles(host, 20);
        using var rights = new OnlyAdministratorsDelete(folder);
        var asked = 0;
        Task<int>? serving = null;

        host.Services.StartAdministrator = async _ =>
        {
            asked++;
            rights.Dispose();
            var connected = await AdministratorTests.ConnectAsync(host);
            serving = connected.Serving;
            return (connected.Session, false);
        };

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("remove", folder, "--yes"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));
        Assert.AreEqual(1, asked);
        Assert.IsNotNull(serving);
        Assert.AreEqual(CliApp.ExitOk, await serving.WaitAsync(TimeSpan.FromSeconds(10)), "The helper keeps administrator rights after bit is done.");
    }

    [TestMethod]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public async Task Remove_Should_KeepToItsTime_WhenManyFilesAreInUse()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, variables: new Dictionary<string, string> { [RemoveCommand.WaitLimitVariable] = "3" });
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var folder = CreateFiles(host, 400);
        var held = Directory.GetFiles(folder).Select(file => new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)).ToList();
        var stopwatch = Stopwatch.StartNew();

        try
        {
            Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("remove", folder, "--yes"), host.Output);
        }
        finally
        {
            held.ForEach(file => file.Dispose());
        }

        StringAssert.Contains(host.FlatOutput, $"Close the apps that use these files, then run bit remove {folder} again.");
        Assert.IsLessThan(TimeSpan.FromSeconds(8), stopwatch.Elapsed, "bit remove waited more than its 3 seconds, with some time for itself.");
    }

    private static string CreateFiles(TestHost host, int count)
    {
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Installed")).FullName;

        for (var i = 0; i < count; i++)
        {
            File.WriteAllText(Path.Combine(folder, $"{i}.h"), "x");
        }

        return folder;
    }

    /// <summary>Lets this account read the folder but not delete anything in it, like an app's folder in Program Files, until it's disposed.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private sealed class OnlyAdministratorsDelete(string path) : Denied(path, FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit);

    /// <summary>Takes rights to the folder from this account until it's disposed.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    internal class Denied : IDisposable
    {
        private readonly DirectoryInfo folder;
        private readonly FileSystemAccessRule denied;

        public Denied(string path, FileSystemRights rights, InheritanceFlags inheritance = InheritanceFlags.None)
        {
            denied = new(WindowsIdentity.GetCurrent().User!, rights, inheritance, PropagationFlags.None, AccessControlType.Deny);
            folder = new DirectoryInfo(path);
            var security = folder.GetAccessControl();
            security.AddAccessRule(denied);
            folder.SetAccessControl(security);
        }

        public void Dispose()
        {
            folder.Refresh();

            if (folder.Exists is false)
                return;

            var security = folder.GetAccessControl();
            security.RemoveAccessRule(denied);
            folder.SetAccessControl(security);
        }
    }

    private static Process HoldFile(string shell, string file, int depth = 0, string? folder = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var arguments = $"/c {string.Concat(Enumerable.Repeat("cmd /c ", depth))}pause {new string('^', (1 << depth) - 1)}> \"{file}\"";
        var process = Process.Start(new ProcessStartInfo(shell, arguments) { WorkingDirectory = folder ?? "", UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        for (var i = 0; i < 50 && File.Exists(file) is false; i++)
        {
            Thread.Sleep(100);
        }

        Assert.IsTrue(File.Exists(file), $"{shell} didn't start in time.");

        return process;
    }

    /// <summary>A process of that name whose current directory is the folder.</summary>
    private static Process StartIn(TestHost host, string name, string folder, string arguments = "")
    {
        return Process.Start(new ProcessStartInfo(CopyShell(host, name), arguments) { WorkingDirectory = folder, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
    }

    private static string CopyShell(TestHost host, string name)
    {
        var app = Path.Combine(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "apps")).FullName, $"{name}.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), app);

        return app;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static async Task<Process> ChildOfAsync(Process parent, string name)
    {
        for (var i = 0; i < 50; i++)
        {
            if (Process.GetProcessesByName(name).FirstOrDefault(process => FolderHolders.ParentOf(process.Id) == parent.Id) is { } child)
                return child;

            await Task.Delay(100);
        }

        throw new AssertFailedException($"{name} didn't start.");
    }

    private static void Stop(Process process)
    {
        if (process.HasExited is false)
        {
            process.Kill();
            process.WaitForExit();
        }
    }

    /// <summary>Answers git as if the folder were the main working tree of a repository, and the folder bit runs in weren't in one.</summary>
    private static void InARepository(TestHost host, string folder)
    {
        var topLevel = folder.Replace('\\', '/');

        host.Runner.On("git", "rev-parse --git-common-dir", 128, "fatal: not a git repository");
        host.Runner.On("git", "rev-parse --show-toplevel", 0, $"{topLevel}\n{topLevel}/.git\n.git\n");
    }

    /// <summary>A repository in a folder named main, pushed to an origin of its own, with a linked worktree on a new branch for each name.</summary>
    private static async Task<(string Main, string[] Worktrees)> CreateRepositoryAsync(TestHost host, params string[] worktrees)
    {
        var origin = Path.Combine(host.Root, "origin.git");
        var main = Path.Combine(host.Root, "main");

        await GitAsync(host.Root, "init", "--bare", "--initial-branch=main", origin);
        await GitAsync(host.Root, "init", "--initial-branch=main", main);
        Write(Path.Combine(main, ".gitignore"), "bin/\n");
        Write(Path.Combine(main, "README.md"), "# Contoso\n");
        await GitAsync(main, "add", ".");
        await GitAsync(main, "commit", "-m", "Start Contoso");
        await GitAsync(main, "remote", "add", "origin", origin);
        await GitAsync(main, "push", "--set-upstream", "origin", "main");

        var paths = worktrees.Select(name => Path.Combine(host.Root, name)).ToArray();

        foreach (var (name, path) in worktrees.Zip(paths))
        {
            await GitAsync(main, "worktree", "add", "-b", name, path);
        }

        return (main, paths);
    }

    private static async Task<string[]> WorktreesAsync(string main)
    {
        var list = await GitAsync(main, "worktree", "list", "--porcelain");

        return [.. list.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.StartsWith("worktree ", StringComparison.Ordinal)).Select(line => Path.GetFileName(line["worktree ".Length..]))];
    }

    private static async Task<string> GitAsync(string folder, params string[] arguments)
    {
        var result = await new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder, Timeout = TimeSpan.FromMinutes(1) });

        Assert.IsTrue(result.Succeeded, $"git {string.Join(' ', arguments)} failed: {result.Output}");
        return result.Output;
    }

    private static string CreateProject(TestHost host)
    {
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;

        Write(Path.Combine(folder, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(folder, "Contoso.Web.slnf"), "{}");
        Write(Path.Combine(folder, "src", "Client", "Contoso.Client.Core", "Program.cs"), "namespace Contoso.Client.Core;");
        Write(Path.Combine(folder, "src", "Client", "Contoso.Client.Core", "node_modules", "sass", "index.js"), "");
        Write(Path.Combine(folder, ".git", "HEAD"), "ref: refs/heads/develop\n");
        ReadOnly(Path.Combine(folder, ".git", "objects", "ab", "cdef0123456789"), "x");
        ReadOnly(Path.Combine(folder, "src", "Client", "Contoso.Client.Core", "locked.txt"), "x");

        return folder;
    }

    private static void ReadOnly(string path, string content)
    {
        Write(path, content);
        File.SetAttributes(path, FileAttributes.ReadOnly);
    }

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
