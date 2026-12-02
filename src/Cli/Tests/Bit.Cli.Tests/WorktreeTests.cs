using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class WorktreeTests
{
    [TestMethod]
    public async Task Add_Should_PutTheTaskNextToTheRepositoryOnANewBranchOffMain()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        File.WriteAllText(Path.Combine(main, ".env"), "OpenAI__ApiKey=local");
        Directory.CreateDirectory(Path.Combine(main, ".claude"));
        File.WriteAllText(Path.Combine(main, ".claude", "settings.local.json"), "{}");
        Directory.CreateDirectory(Path.Combine(main, "bin"));
        File.WriteAllText(Path.Combine(main, "bin", "app.local.json"), "{}");
        await GitAsync(main, "commit", "--allow-empty", "-m", "Second");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "jane/42/cart-discounts"), host.Output);

        var folder = Path.Combine($"{main}.Worktrees", "cart-discounts");
        Assert.AreEqual("jane/42/cart-discounts", (await GitAsync(folder, "branch", "--show-current")).Trim());
        Assert.AreEqual((await GitAsync(main, "rev-parse", "main")).Trim(), (await GitAsync(folder, "rev-parse", "HEAD")).Trim());
        Assert.AreEqual("OpenAI__ApiKey=local", File.ReadAllText(Path.Combine(folder, ".env")));
        Assert.IsTrue(File.Exists(Path.Combine(folder, ".claude", "settings.local.json")));
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "bin")), "Build output isn't copied.");
        StringAssert.Contains(host.FlatOutput, "Copied 2 local files");
    }

    [TestMethod]
    public async Task Add_Should_CheckOutABranchThatExistsAndRefuseOneCheckedOutElsewhere()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        await GitAsync(main, "branch", "cart");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "cart"), host.Output);
        StringAssert.Contains(host.FlatOutput, "on the existing branch");

        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "add", "cart", "--path", Path.Combine(host.Root, "another")), host.Output);
        StringAssert.Contains(host.FlatOutput, "cart is already checked out in");
    }

    [TestMethod]
    public async Task List_Should_ShowEachWorktreeWithWhatIsNotCommittedOrPushed()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "cart"), host.Output);
        var folder = Path.Combine($"{main}.Worktrees", "cart");
        File.WriteAllText(Path.Combine(folder, "notes.md"), "draft");
        await GitAsync(folder, "commit", "--allow-empty", "-m", "Cart");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, folder, "worktree", "list"), host.Output);

        StringAssert.Contains(host.FlatOutput, "(main)");
        StringAssert.Contains(host.FlatOutput, "cart cart 1 file 2 commits", "With no remote, no commit is pushed.");
    }

    [TestMethod]
    public async Task Remove_Should_DeleteTheFolderAndTakeItOffTheWorktrees()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "jane/7/cart"), host.Output);
        var folder = Path.Combine($"{main}.Worktrees", "cart");
        Directory.CreateDirectory(Path.Combine(folder, "bin"));
        File.WriteAllText(Path.Combine(folder, "bin", "Contoso.dll"), "x");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "remove", "jane/7/cart", "--yes", "--delete-branch"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));
        Assert.IsFalse((await GitAsync(main, "worktree", "list", "--porcelain")).Contains("cart", StringComparison.Ordinal));
        Assert.AreEqual("", (await GitAsync(main, "branch", "--list", "jane/7/cart")).Trim());
        StringAssert.Contains(host.FlatOutput, "Deleted the branch jane/7/cart");
    }

    [TestMethod]
    public async Task Remove_Should_KeepTheBranchAndForgetAWorktreeWhoseFolderIsGone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "cart"), host.Output);
        Directory.Delete(Path.Combine($"{main}.Worktrees", "cart"), recursive: true);

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "remove", "cart", "--yes"), host.Output);

        Assert.HasCount(1, Worktrees.Parse(await GitAsync(main, "worktree", "list", "--porcelain")));
        Assert.AreEqual("cart", (await GitAsync(main, "branch", "--list", "cart")).Trim());
        StringAssert.Contains(host.FlatOutput, "The branch cart stays in the repository");
    }

    [TestMethod]
    public async Task Remove_Should_RefuseTheMainWorkingTreeAndAWorktreeItDoesntKnow()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);

        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "remove", main, "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "is the repository's main working tree");

        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "remove", "nothing", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "has no worktree but its main working tree");
        Assert.IsTrue(Directory.Exists(main));
    }

    [TestMethod]
    public async Task Remove_Should_KnowTheMainWorkingTreeThroughALink()
    {
        // git lists a worktree at the path its links lead to, as on macOS, where /var is a link to /private/var. Windows
        // paths are compared without following links.
        if (OperatingSystem.IsWindows() || await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        var link = Path.Combine(host.Root, "link-to-the-repository");
        Directory.CreateSymbolicLink(link, main);

        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "remove", link, "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "is the repository's main working tree");
        Assert.IsTrue(Directory.Exists(main));
    }

    [TestMethod]
    public void Parse_Should_ReadGitsPorcelainList()
    {
        // git prints the folders the way the machine writes them, so a root this machine has.
        var root = OperatingSystem.IsWindows() ? "D:/" : "/";
        var worktrees = Worktrees.Parse($"""
            worktree {root}Sources/Contoso
            HEAD 1111111111111111111111111111111111111111
            branch refs/heads/main

            worktree {root}Sources/Contoso.Worktrees/cart
            HEAD 2222222222222222222222222222222222222222
            branch refs/heads/jane/42/cart
            locked on a removable drive

            worktree {root}Sources/Contoso.Worktrees/gone
            HEAD 3333333333333333333333333333333333333333
            detached
            prunable gitdir file points to non-existent location
            """);

        Assert.HasCount(3, worktrees);
        Assert.IsTrue(worktrees[0].IsMain);
        Assert.AreEqual("jane/42/cart", worktrees[1].Branch);
        Assert.IsTrue(worktrees[1].IsLocked);
        Assert.IsNull(worktrees[2].Branch);
        Assert.IsTrue(worktrees[2].FolderIsGone);
        Assert.AreSame(worktrees[1], Worktrees.Find(worktrees, "jane/42/cart", root));
        Assert.AreSame(worktrees[1], Worktrees.Find(worktrees, "cart", root));
    }

    private static async Task<string> CreateRepositoryAsync(TestHost host)
    {
        var main = Directory.CreateDirectory(Path.Combine(host.Root, "Contoso")).FullName;
        await GitAsync(main, "init", "-b", "main");
        File.WriteAllText(Path.Combine(main, ".gitignore"), ".env\n*.local.json\nbin/\n");
        File.WriteAllText(Path.Combine(main, "README.md"), "# Contoso");
        await GitAsync(main, "add", ".");
        await GitAsync(main, "commit", "-m", "First");
        return main;
    }

    private static async Task<string> GitAsync(string folder, params string[] arguments)
    {
        using var host = new TestHost(variables: GitIdentity.RealPath());
        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder });
        Assert.IsTrue(result.Succeeded, $"git {string.Join(' ', arguments)}: {result.Output}");
        return result.Output;
    }

    private static Task<int> RunInAsync(TestHost host, string directory, params string[] args)
    {
        var environment = new CliEnvironment
        {
            Os = host.Environment.Os,
            Architecture = host.Environment.Architecture,
            HomeDirectory = host.Home,
            CurrentDirectory = directory,
            Variables = host.Environment.Variables,
            IsInputRedirected = true,
            IsOutputRedirected = true
        };

        var services = new CliServices(environment, host.Console, runner: new ProcessRunner(environment, CliLog.None));

        return CliApp.BuildRootCommand(() => services)
            .Parse(args)
            .InvokeAsync(new System.CommandLine.InvocationConfiguration { EnableDefaultExceptionHandler = false, Output = new StringWriter(), Error = new StringWriter() });
    }
}
