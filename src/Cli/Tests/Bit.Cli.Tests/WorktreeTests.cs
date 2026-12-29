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
    }

    [TestMethod]
    public async Task Add_Should_LeaveTheLocalFilesOfTheWorktreesAndRepositoriesInsideTheMainWorkingTree()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        File.AppendAllText(Path.Combine(main, ".gitignore"), ".claude/worktrees/\n/payments/\n");
        Directory.CreateDirectory(Path.Combine(main, ".claude"));
        File.WriteAllText(Path.Combine(main, ".claude", "settings.local.json"), "{}");
        var orders = Path.Combine(main, ".claude", "worktrees", "orders");
        await GitAsync(main, "worktree", "add", "--quiet", "-b", "orders", orders);
        Directory.CreateDirectory(Path.Combine(orders, ".claude"));
        File.WriteAllText(Path.Combine(orders, ".claude", "settings.local.json"), "{}");
        await GitAsync(main, "clone", "--quiet", main, "payments");
        File.WriteAllText(Path.Combine(main, "payments", ".env"), "Stripe__ApiKey=local");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "cart"), host.Output);

        var folder = Path.Combine($"{main}.Worktrees", "cart");
        Assert.IsTrue(File.Exists(Path.Combine(folder, ".claude", "settings.local.json")));
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, ".claude", "worktrees")));
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "payments")));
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
        Assert.AreEqual("cart", (await GitAsync(Path.Combine($"{main}.Worktrees", "cart"), "branch", "--show-current")).Trim());

        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "add", "cart", "--path", Path.Combine(host.Root, "another")), host.Output);
        Assert.IsFalse(Directory.Exists(Path.Combine(host.Root, "another")));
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

        StringAssert.Contains(host.FlatOutput, "1 file");
        StringAssert.Contains(host.FlatOutput, "2 commits", "With no remote, no commit is pushed.");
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
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Remove_Should_ChangeNothing_WhenTheAnswerIsNo(bool deleteBranch)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        var prompter = new ScriptedPrompter().On("Delete", false);
        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        var folder = Path.Combine($"{main}.Worktrees", "cart");
        await GitAsync(main, "worktree", "add", "--quiet", "-b", "cart", folder);
        File.WriteAllText(Path.Combine(folder, "Cart.cs"), "// a day's work");

        string[] arguments = ["worktree", "remove", "cart", .. deleteBranch ? ["--delete-branch"] : Array.Empty<string>()];
        var exitCode = await RunInAsync(host, prompter, main, arguments);

        Assert.AreEqual(CliApp.ExitOk, exitCode, host.Output);
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Cart.cs")), $"The folder is gone after No.\n{host.Output}");
        StringAssert.Contains(await GitAsync(main, "branch", "--list", "cart"), "cart");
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
        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "remove", "nothing", "--yes"), host.Output);
        Assert.IsTrue(Directory.Exists(main));

        var folder = Path.Combine($"{main}.Worktrees", "cart");
        await GitAsync(main, "worktree", "add", "--quiet", "-b", "cart", folder);
        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, folder, "worktree", "remove", "", "--yes"), host.Output);
        Assert.IsTrue(File.Exists(Path.Combine(folder, "README.md")), "It was run in the worktree, but doesn't name it.");
        Assert.DoesNotContain("bit remove", host.FlatOutput, "Not how to delete the whole repository.");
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
        Assert.IsTrue(Directory.Exists(main));
    }

    [TestMethod]
    public async Task AddAndRemove_Should_BringTheMainWorkingTreeUpToOriginsMain()
    {
        // An AI tool reads AGENTS.md and the skills from the main working tree, so a change to them merged from a task's
        // worktree reaches the next chat only once the main working tree has it.
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, teammate) = await CloneFromOriginAsync(host);
        await PushAsync(teammate, "README.md", "# Contoso, merged by a teammate");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "jane/7/agents"), host.Output);

        Assert.AreEqual("# Contoso, merged by a teammate", File.ReadAllText(Path.Combine(main, "README.md")));

        var folder = Path.Combine($"{main}.Worktrees", "agents");
        await PushAsync(folder, "AGENTS.md", "# Run the tests first");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "remove", "agents", "--yes", "--delete-branch"), host.Output);

        Assert.AreEqual("# Run the tests first", File.ReadAllText(Path.Combine(main, "AGENTS.md")));
    }

    [TestMethod]
    public async Task Add_Should_LeaveTheMainWorkingTreeWhenAChangeOrAnotherBranchIsInTheWay()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, teammate) = await CloneFromOriginAsync(host);
        await PushAsync(teammate, "README.md", "# Contoso, merged by a teammate");
        File.WriteAllText(Path.Combine(main, "README.md"), "# Contoso, not committed");
        await GitAsync(main, "config", "merge.autoStash", "true"); // which would stash the change, move main and leave a conflict when it puts it back

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "cart"), host.Output);

        Assert.AreEqual("# Contoso, not committed", File.ReadAllText(Path.Combine(main, "README.md")));
        Assert.AreEqual("# Contoso, merged by a teammate", File.ReadAllText(Path.Combine($"{main}.Worktrees", "cart", "README.md")), "The task still starts off origin's main.");

        await GitAsync(main, "checkout", "--quiet", "-b", "draft");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "orders"), host.Output);

        Assert.AreEqual("draft", (await GitAsync(main, "branch", "--show-current")).Trim());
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

    [TestMethod]
    public void Find_Should_NameNone_WhenTwoWorktreesShareTheName()
    {
        var root = OperatingSystem.IsWindows() ? @"D:\" : "/";
        Worktree main = new($"{root}Contoso", "main", null, true, false, false);
        Worktree jane = new(Path.Combine($"{root}Contoso.Worktrees", "cart"), "jane/1/cart", null, false, false, false);
        Worktree agent = new(Path.Combine($"{root}Contoso", ".claude", "worktrees", "cart"), "agent/cart", null, false, false, false);
        Worktree[] all = [main, jane, agent];

        Assert.IsNull(Worktrees.Find(all, "cart", root));
        Assert.AreSame(agent, Worktrees.Find(all, "agent/cart", root));
        Assert.AreSame(jane, Worktrees.Find(all, jane.Folder, root));
    }

    [TestMethod]
    public async Task Add_Should_SayWhereTheBranchIs_WhenItRunsAgain()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        await GitAsync(main, "worktree", "add", "--quiet", "-b", "jane/7/cart", Path.Combine($"{main}.Worktrees", "cart"));

        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "add", "jane/7/cart"), host.Output);

        StringAssert.Contains(host.FlatOutput, "jane/7/cart is already checked out in");
    }

    [TestMethod]
    public async Task Add_Should_AskForAnotherFolder_WhenAnotherTaskHasIt()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        await GitAsync(main, "worktree", "add", "--quiet", "-b", "jane/7/cart", Path.Combine($"{main}.Worktrees", "cart"));

        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "add", "bob/9/cart"), host.Output);

        StringAssert.Contains(host.FlatOutput, "--path");
        Assert.DoesNotContain("bit worktree remove", host.FlatOutput, "The folder is another task's.");
    }

    [TestMethod]
    public async Task Add_Should_CopyALocalFileFromAFolderWithAnyName()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        Directory.CreateDirectory(Path.Combine(main, "فروشگاه"));
        File.WriteAllText(Path.Combine(main, "فروشگاه", "about.md"), "# Shop");
        await GitAsync(main, "add", ".");
        await GitAsync(main, "commit", "--quiet", "-m", "Shop");
        File.WriteAllText(Path.Combine(main, "فروشگاه", ".env"), "Stripe__ApiKey=local");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "add", "cart"), host.Output);

        Assert.IsTrue(File.Exists(Path.Combine($"{main}.Worktrees", "cart", "فروشگاه", ".env")), host.Output);
    }

    [TestMethod]
    public async Task Fetch_Should_NotAskForASignIn()
    {
        using var host = new TestHost();

        await new Worktrees(host.Services, host.WorkingDirectory).FetchAsync(CancellationToken.None);

        Assert.AreEqual("0", host.Runner.Calls.Single().Environment?["GIT_TERMINAL_PROMPT"]);
    }

    [TestMethod]
    public async Task Add_Should_GiveTheCheckoutOfABigRepositoryItsTime()
    {
        using var host = new TestHost();
        host.Runner.On("git", "worktree list", 0, $"worktree {Path.Combine(host.Root, "Contoso").Replace('\\', '/')}\nHEAD 1111111111111111111111111111111111111111\nbranch refs/heads/main\n");
        host.Runner.On("git", "show-ref", 1);

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("worktree", "add", "cart"), host.Output);

        var add = host.Runner.Calls.Single(call => call.Arguments is ["worktree", "add", ..]);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromMinutes(30), add.Timeout!.Value);
    }

    [TestMethod]
    public async Task List_Should_ShowAFolderWithSquareBrackets()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host, "[client] shop");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "list"), host.Output);

        StringAssert.Contains(host.FlatOutput, "[client] shop");
    }

    [TestMethod]
    public async Task List_Should_FindAnOldBranchsPullRequest()
    {
        using var host = new TestHost();
        var main = Directory.CreateDirectory(Path.Combine(host.Root, "Contoso")).FullName;
        var cart = Directory.CreateDirectory(Path.Combine(host.Root, "Contoso.Worktrees", "cart")).FullName;
        host.Runner.Executables["gh"] = "gh";
        host.Runner.On("git", "worktree list", 0, $"worktree {main}\nbranch refs/heads/main\n\nworktree {cart}\nbranch refs/heads/jane/7/cart\n");
        // More than 200 newer pull requests: only a question about the branch itself finds it
        host.Runner.On("gh", "pr list", spec => new ProcessResult { ExitCode = 0, Output = spec.Arguments.Contains("--head") && spec.Arguments.Contains("jane/7/cart") ? """[{"number":12,"state":"MERGED","headRefName":"jane/7/cart"}]""" : "[]" });

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("worktree", "list"), host.Output);

        StringAssert.Contains(host.FlatOutput, "#12 merged");
    }

    [TestMethod]
    public async Task Remove_Should_KeepALockedWorktreeWhoseFolderIsOutOfReach()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        var folder = Path.Combine($"{main}.Worktrees", "cart");
        await GitAsync(main, "worktree", "add", "--quiet", "-b", "cart", folder);
        await GitAsync(main, "worktree", "lock", "--reason", "on a removable drive", folder);
        Directory.Move(folder, Path.Combine(host.Root, "unplugged"));

        Assert.AreEqual(CliApp.ExitFailed, await RunInAsync(host, main, "worktree", "remove", "cart", "--yes", "--delete-branch"), host.Output);

        StringAssert.Contains(host.FlatOutput, "on a removable drive");
        Assert.HasCount(2, Worktrees.Parse(await GitAsync(main, "worktree", "list", "--porcelain")));
        StringAssert.Contains(await GitAsync(main, "branch", "--list", "cart"), "cart");
    }

    [TestMethod]
    public async Task Remove_Should_AskBeforeItDeletesTheBranch_WhenTheFolderIsGone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, _) = await CloneFromOriginAsync(host);
        var folder = Path.Combine($"{main}.Worktrees", "cart");
        await GitAsync(main, "worktree", "add", "--quiet", "--no-track", "-b", "cart", folder);
        await GitAsync(folder, "commit", "--quiet", "--allow-empty", "-m", "Cart");
        Directory.Delete(folder, recursive: true);

        Assert.AreEqual(CliApp.ExitUsage, await RunInAsync(host, main, "worktree", "remove", "cart", "--delete-branch"), host.Output);

        StringAssert.Contains(host.FlatOutput, "1 commit");
        StringAssert.Contains(await GitAsync(main, "branch", "--list", "cart"), "cart");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "remove", "cart", "--delete-branch", "--yes"), host.Output);

        Assert.AreEqual("", (await GitAsync(main, "branch", "--list", "cart")).Trim());
    }

    [TestMethod]
    public async Task Remove_Should_SayThatTheBranchsCommitsGoWithIt()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var (main, _) = await CloneFromOriginAsync(host);
        var folder = Path.Combine($"{main}.Worktrees", "cart");
        await GitAsync(main, "worktree", "add", "--quiet", "--no-track", "-b", "jane/42/cart-discounts", folder);
        await GitAsync(folder, "commit", "--quiet", "--allow-empty", "-m", "Cart");
        var commit = (await GitAsync(folder, "rev-parse", "--short", "HEAD")).Trim();

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "remove", "cart", "--yes", "--delete-branch"), host.Output);

        StringAssert.Contains(host.FlatOutput, "1 commit that isn't pushed");
        Assert.DoesNotContain("branch stays", host.FlatOutput);
        StringAssert.Contains(host.FlatOutput, $"git branch jane/42/cart-discounts {commit} brings it back");
        await GitAsync(main, "branch", "jane/42/cart-discounts", commit);
    }

    [TestMethod]
    public async Task Remove_Should_FinishAWorktreeThatHasNoGitFileLeft()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        var folder = Path.Combine($"{main}.Worktrees", "cart");
        await GitAsync(main, "worktree", "add", "--quiet", "-b", "cart", folder);
        File.Delete(Path.Combine(folder, ".git"));

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, new ScriptedPrompter().On("Delete", false), main, ["worktree", "remove", "cart"]), host.Output);
        Assert.IsTrue(File.Exists(Path.Combine(folder, "README.md")), "The answer was No.");

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "remove", "cart", "--yes"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));
        Assert.HasCount(1, Worktrees.Parse(await GitAsync(main, "worktree", "list", "--porcelain")));
    }

    [TestMethod]
    public async Task Remove_Should_Fail_WhenItCantDeleteTheBranch()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        var folder = Path.Combine($"{main}.Worktrees", "cart");
        await GitAsync(main, "worktree", "add", "--quiet", "-b", "cart", folder);
        await GitAsync(main, "worktree", "add", "--quiet", "--force", Path.Combine($"{main}.Worktrees", "review"), "cart");

        Assert.AreEqual(CliApp.ExitFailed, await RunInAsync(host, main, "worktree", "remove", folder, "--yes", "--delete-branch"), host.Output);

        Assert.IsFalse(Directory.Exists(folder));
        StringAssert.Contains(host.FlatOutput, "Couldn't delete the branch cart");
    }

    [TestMethod]
    public async Task Remove_Should_SayThatADetachedWorktreeHasNoBranchToDelete()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var main = await CreateRepositoryAsync(host);
        await GitAsync(main, "worktree", "add", "--quiet", "--detach", Path.Combine($"{main}.Worktrees", "cart"));

        Assert.AreEqual(CliApp.ExitOk, await RunInAsync(host, main, "worktree", "remove", "cart", "--yes", "--delete-branch"), host.Output);

        StringAssert.Contains(host.FlatOutput, "no branch to delete");
    }

    private static async Task<string> CreateRepositoryAsync(TestHost host, string name = "Contoso")
    {
        var main = Directory.CreateDirectory(Path.Combine(host.Root, name)).FullName;
        await GitAsync(main, "init", "-b", "main");
        File.WriteAllText(Path.Combine(main, ".gitignore"), ".env\n*.local.json\nbin/\n");
        File.WriteAllText(Path.Combine(main, "README.md"), "# Contoso");
        await GitAsync(main, "add", ".");
        await GitAsync(main, "commit", "-m", "First");
        return main;
    }

    /// <summary>A main working tree cloned from a bare origin, as a repository on GitHub is cloned, and a teammate's repository that pushes to it.</summary>
    private static async Task<(string Main, string Teammate)> CloneFromOriginAsync(TestHost host)
    {
        var teammate = await CreateRepositoryAsync(host);
        var origin = Path.Combine(host.Root, "origin.git");
        await GitAsync(host.Root, "clone", "--quiet", "--bare", teammate, origin);
        await GitAsync(teammate, "remote", "add", "origin", origin);
        var main = Path.Combine(host.Root, "Shop");
        await GitAsync(host.Root, "clone", "--quiet", origin, main);
        return (main, teammate);
    }

    /// <summary>Commits a file in <paramref name="folder"/> and pushes it to origin's main, as a merged pull request lands there.</summary>
    private static async Task PushAsync(string folder, string file, string content)
    {
        File.WriteAllText(Path.Combine(folder, file), content);
        await GitAsync(folder, "add", file);
        await GitAsync(folder, "commit", "--quiet", "-m", file);
        await GitAsync(folder, "push", "--quiet", "origin", "HEAD:main");
    }

    private static async Task<string> GitAsync(string folder, params string[] arguments)
    {
        using var host = new TestHost(variables: GitIdentity.RealPath());
        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder });
        Assert.IsTrue(result.Succeeded, $"git {string.Join(' ', arguments)}: {result.Output}");
        return result.Output;
    }

    private static Task<int> RunInAsync(TestHost host, string directory, params string[] args) => RunInAsync(host, null, directory, args);

    private static Task<int> RunInAsync(TestHost host, IPrompter? prompter, string directory, string[] args)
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

        var services = new CliServices(environment, host.Console, prompter, new ProcessRunner(environment, CliLog.None));

        return CliApp.BuildRootCommand(() => services)
            .Parse(args)
            .InvokeAsync(new System.CommandLine.InvocationConfiguration { EnableDefaultExceptionHandler = false, Output = new StringWriter(), Error = new StringWriter() });
    }
}
