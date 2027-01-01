using System.Net;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class HookTests
{
    // Built at run time, so no line of this file is a token or a key that a scanner of this repository would stop
    private static readonly string gitHubToken = "ghp_" + new string('x', 36);

    private static readonly string privateKey = $"-----BEGIN {"PRIVATE"} KEY-----\n{new string('A', 64)}\n{new string('B', 40)}\n-----END {"PRIVATE"} KEY-----\n";

    private static readonly string marker = "bit" + ":private";

    [TestMethod]
    public async Task PreCommit_Should_StopSecretsAndFilesThatMustNotBeCommitted()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);

        Write(repository, ".env", "OpenAI__ApiKey=local");
        Write(repository, "deploy/production.env", "DB_PASSWORD=local");
        Write(repository, "src/Server/Settings.cs", $"namespace Contoso;\n\npublic static class Settings\n{{\n    public const string Token = \"{gitHubToken}\";\n}}\n");
        Write(repository, "deploy/signing.pem", privateKey);
        Write(repository, "deploy/legacy.pem", $"-----BEGIN RSA {"PRIVATE"} KEY-----\nProc-Type: 4,ENCRYPTED\nDEK-Info: AES-128-CBC,{new string('0', 32)}\n\n{new string('A', 64)}\n-----END RSA {"PRIVATE"} KEY-----\n");
        Write(repository, "src/Client/Platforms/Android/release.keystore", "keystore");
        Write(repository, ".playwright-mcp/page-2026-12-08.png", "png");
        Write(repository, "media/demo.mp4", new string('x', 11 * 1024 * 1024));
        await GitAsync(repository, "add", "-A");

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("hook", "pre-commit"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Matches(output, new System.Text.RegularExpressions.Regex(@"(^| )\.env "));

        foreach (var finding in new[] { "deploy/production.env", "src/Server/Settings.cs:5", "deploy/signing.pem:1", "deploy/legacy.pem:1", "src/Client/Platforms/Android/release.keystore", ".playwright-mcp/page-2026-12-08.png", "media/demo.mp4" })
        {
            StringAssert.Contains(output, finding);
        }

        Assert.IsFalse(output.Contains(gitHubToken, StringComparison.Ordinal), "A finding names the kind of secret, never its value.");
    }

    [TestMethod]
    public async Task PreCommit_Should_ReadTheWholeOfAnAddedFileAndAKeyUnderAHeaderThatWasThere()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);

        Write(repository, "deploy/signing.pem", $"-----BEGIN {"PRIVATE"} KEY-----\nplaceholder\n-----END {"PRIVATE"} KEY-----\n");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-q", "-m", "Placeholder");

        Write(repository, "deploy/signing.pem", privateKey);
        Write(repository, "build.log", $"Restoring 50%\r100%\nusing {gitHubToken}\n");
        Write(repository, "notes.txt", $"a line\r\r\nanother\r\r\n{gitHubToken}\r\r\n");
        Write(repository, "progress.txt", $"50%\rusing {gitHubToken}\n");
        await GitAsync(repository, "add", "-A");

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("hook", "pre-commit"), host.Output);

        foreach (var finding in new[] { "deploy/signing.pem:1", "build.log:2", "notes.txt:3", "progress.txt:1" })
        {
            StringAssert.Contains(host.FlatOutput, finding);
        }
    }

    [TestMethod]
    public async Task TheAdvice_Should_FitWhatStoppedTheCommitOrThePush()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);

        Write(repository, "media/demo.mp4", new string('x', 11 * 1024 * 1024));
        await GitAsync(repository, "add", "-A");
        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("hook", "pre-commit"), host.Output);
        StringAssert.Contains(host.FlatOutput, "stays out of git");
        Assert.IsFalse(host.FlatOutput.Contains(".gitleaks.toml", StringComparison.Ordinal), "The size has no allowlist.");

        using var second = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        repository = await CreateRepositoryAsync(second);
        Write(repository, ".gitleaks.toml", "[allowlist]\npaths = [ \"a\" \"b\" ]\n");
        Write(repository, "src/Settings.cs", $"var token = \"{gitHubToken}\";\n");
        await GitAsync(repository, "add", "-A");
        Assert.AreEqual(CliApp.ExitCheckFailed, await second.RunAsync("hook", "pre-commit"), second.Output);
        StringAssert.Contains(second.FlatOutput, "git add it again");
        StringAssert.Contains(second.FlatOutput, "gitleaks:allow");
        StringAssert.Contains(second.FlatOutput, ".gitleaks.toml can't be read");
        Assert.IsFalse(second.FlatOutput.Contains("stays out of git", StringComparison.Ordinal));

        await GitAsync(repository, "commit", "-q", "--no-verify", "-m", "Token");
        var before = second.FlatOutput.Length;
        Assert.AreEqual(CliApp.ExitCheckFailed, await PrePushAsync(second, repository, "origin", "https://git.contoso.com/contoso/app.git"), second.Output);
        StringAssert.Contains(second.FlatOutput[before..], ".gitleaks.toml");
        Assert.IsFalse(second.FlatOutput[before..].Contains("with a gitleaks:allow comment", StringComparison.Ordinal), "A comment in a later commit doesn't change the one that is pushed.");
    }

    [TestMethod]
    public async Task PreCommit_Should_LetACommitThroughThatHasNothingToStop()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);

        Write(repository, ".gitleaks.toml", "[extend]\nuseDefault = true\n\n[allowlist]\ndescription = \"Values for a developer's machine only\"\npaths = [\n    '''(^|/)appsettings\\.Development\\.json$''',\n    '''(^|/)AppCertificate\\.key$''',\n]\n");
        Write(repository, "src/Server/appsettings.Development.json", $"{{ \"GitHub\": {{ \"Token\": \"{gitHubToken}\" }} }}");
        Write(repository, "src/Server/AppCertificate.key", privateKey);
        Write(repository, "src/Server/Keys.cs", $"var pem = $\"-----BEGIN {"PRIVATE"} KEY-----\\n{{Body(key)}}\\n-----END {"PRIVATE"} KEY-----\";\nvar sample = \"{gitHubToken}\"; // gitleaks:allow\n");
        Write(repository, ".env.example", "OpenAI__ApiKey=");
        Write(repository, "src/Client/Fonts/NotoSansSC-Regular.otf", new string('x', 9 * 1024 * 1024));
        Write(repository, "README.md", "# Contoso\n\nA new line.\n");
        await GitAsync(repository, "add", "-A");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("hook", "pre-commit"), host.Output);
        Assert.AreEqual("", host.Output, "A hook says nothing when all is well.");
    }

    [TestMethod]
    public async Task PrePush_Should_StopPrivateContentToAPublicRemote_EvenWhenALaterCommitTakesItAway()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        var remote = await CreateRemoteAsync(host, repository);
        await GitAsync(repository, "config", "remote.origin.public", "true");

        Write(repository, "src/Workbench/Boards/Pricing/PricingBoard.razor", $"@* {marker} *@\n<h1>Next year's prices</h1>\n");
        Write(repository, "src/Workbench/Boards/Roadmap/RoadmapBoard.razor", $"\uFEFF@* {marker} *@\n<h1>Next year's plan</h1>\n");
        Write(repository, "notes.md", $"# Notes\n\n<!-- {marker} -->\nWhat the investor said.\n");
        Write(repository, "docs/boards.md", $"A private board starts with `@* {marker} *@`, which the pre-push hook looks for.\n");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-m", "Prices");
        var withPrices = (await GitAsync(repository, "rev-parse", "HEAD")).Trim();
        await GitAsync(repository, "rm", "-q", "src/Workbench/Boards/Pricing/PricingBoard.razor", "notes.md");
        await GitAsync(repository, "commit", "-m", "Not those");

        Assert.AreEqual(CliApp.ExitCheckFailed, await PrePushAsync(host, repository, "origin", remote), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, $"{withPrices[..8]} src/Workbench/Boards/Pricing/PricingBoard.razor:1");
        StringAssert.Contains(output, $"{withPrices[..8]} src/Workbench/Boards/Roadmap/RoadmapBoard.razor:1");
        StringAssert.Contains(output, $"{withPrices[..8]} notes.md:3");
        Assert.IsFalse(output.Contains("docs/boards.md", StringComparison.Ordinal), "Only a line that starts with the marker counts, not one that names it.");
    }

    [TestMethod]
    public async Task PrePush_Should_LetPrivateContentReachARemoteThatIsNotPublic()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        var remote = await CreateRemoteAsync(host, repository);
        await GitAsync(repository, "config", "remote.origin.public", "false");

        Write(repository, "src/Workbench/Boards/Pricing/PricingBoard.razor", $"@* {marker} *@\n<h1>Next year's prices</h1>\n");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-m", "Prices");

        Assert.AreEqual(CliApp.ExitOk, await PrePushAsync(host, repository, "origin", remote), host.Output);
        Assert.AreEqual("", host.Output);
    }

    [TestMethod]
    public async Task PrePush_Should_CheckOnlyTheCommitsTheRemoteDoesNotHave()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        var remote = await CreateRemoteAsync(host, repository);

        // Pushed before the hooks, as a commit made with --no-verify would be
        Write(repository, "old.env", "DB_PASSWORD=local");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-m", "Old");
        await GitAsync(repository, "push", "-q", "origin", "main");

        Write(repository, "README.md", "# Contoso\n\nMore.\n");
        await GitAsync(repository, "commit", "-qam", "Clean");

        Assert.AreEqual(CliApp.ExitOk, await PrePushAsync(host, repository, "origin", remote), host.Output);

        Write(repository, "src/Settings.cs", $"var token = \"{gitHubToken}\";\n");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-q", "--no-verify", "-m", "Token");
        var withToken = (await GitAsync(repository, "rev-parse", "HEAD")).Trim();

        Assert.AreEqual(CliApp.ExitCheckFailed, await PrePushAsync(host, repository, "origin", remote), host.Output);
        StringAssert.Contains(host.FlatOutput, $"{withToken[..8]} src/Settings.cs:1");
        Assert.IsFalse(host.FlatOutput.Contains("old.env", StringComparison.Ordinal), "What the remote has already isn't checked again.");
    }

    [TestMethod]
    public async Task PrePush_Should_CheckWhatTheRemoteHasNot_WhenItsTrackingRefsAreAnotherRepositorys()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        await CreateRemoteAsync(host, repository);
        await GitAsync(repository, "config", "remote.origin.public", "true");
        var publicRemote = Path.Combine(host.Root, "public.git").Replace('\\', '/');
        await GitAsync(host.Root, "init", "-q", "--bare", "-b", "main", publicRemote);
        var none = new string('0', 40);

        Write(repository, "Board.razor", $"@* {marker} *@\n");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-q", "-m", "Board");
        await GitAsync(repository, "push", "-q", "origin", "main");

        // origin fetches from the private repository and pushes to a public one
        await GitAsync(repository, "config", "remote.origin.pushurl", publicRemote);
        await GitAsync(repository, "checkout", "-q", "-b", "cart");
        Write(repository, "README.md", "# Contoso\n\nCart.\n");
        await GitAsync(repository, "commit", "-qam", "Cart");
        var cart = (await GitAsync(repository, "rev-parse", "HEAD")).Trim();
        host.Services.ReadStandardInput = () => $"refs/heads/cart {cart} refs/heads/cart {none}\n";

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("hook", "pre-push", "origin", publicRemote), host.Output);
        StringAssert.Contains(host.FlatOutput, "Board.razor:1");

        // origin's address changed to the public repository since its tracking refs were fetched
        await GitAsync(repository, "config", "--unset", "remote.origin.pushurl");
        await GitAsync(repository, "remote", "set-url", "origin", publicRemote);
        await GitAsync(repository, "checkout", "-q", "main");
        var main = (await GitAsync(repository, "rev-parse", "HEAD")).Trim();

        // Nothing here says what the public repository has: a branch of a name neither has, and a tag without a branch
        foreach (var refs in new[] { $"refs/heads/main {main} refs/heads/main {none}\n", $"refs/heads/main {main} refs/heads/other {none}\n", $"refs/tags/v1 {main} refs/tags/v1 {none}\n" })
        {
            host.Services.ReadStandardInput = () => refs;

            Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("hook", "pre-push", "origin", publicRemote), refs + host.Output);
        }
    }

    [TestMethod]
    public async Task PrePush_Should_AskARemoteItNeverFetchedWhatItHas()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        var remote = await CreateRemoteAsync(host, repository);
        Write(repository, "old.env", "DB_PASSWORD=local");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-m", "Old");
        await GitAsync(repository, "push", "-q", remote, "main");
        await GitAsync(repository, "remote", "add", "other", remote);
        await GitAsync(repository, "checkout", "-q", "-b", "cart");
        Write(repository, "README.md", "# Contoso\n\nCart.\n");
        await GitAsync(repository, "commit", "-qam", "Cart");
        var cart = (await GitAsync(repository, "rev-parse", "HEAD")).Trim();
        host.Services.ReadStandardInput = () => $"refs/heads/cart {cart} refs/heads/cart {new string('0', 40)}\n";

        // By the name of a remote without tracking refs, and by its address alone
        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("hook", "pre-push", "other", remote), host.Output);
        await GitAsync(repository, "remote", "remove", "other");
        await GitAsync(repository, "remote", "remove", "origin");
        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("hook", "pre-push", remote, remote), host.Output);
    }

    [TestMethod]
    public async Task PrePush_Should_ReadAPushOfManyBranches()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        var head = (await GitAsync(repository, "rev-parse", "HEAD")).Trim();
        var commits = string.Concat(Enumerable.Range(0, 1200).Select(i => $"commit refs/heads/b{i}\ncommitter A <a@example.com> {1_700_000_000 + i} +0000\ndata 1\nx\nfrom {head}\n\n"));
        var import = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = ["fast-import", "--quiet"], WorkingDirectory = repository, StandardInput = commits });
        Assert.IsTrue(import.Succeeded, import.Output);
        var refs = await GitAsync(repository, "for-each-ref", $"--format=%(refname) %(objectname) %(refname) {new string('0', 40)}", "refs/heads/b*");
        host.Services.ReadStandardInput = () => refs;

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("hook", "pre-push", "https://git.contoso.com/a/b.git", "https://git.contoso.com/a/b.git"), host.Output);
        Assert.AreEqual("", host.Output);
    }

    [TestMethod]
    public async Task PrePush_Should_CheckNothingWhenItDeletesABranch()
    {
        using var host = new TestHost();
        host.Services.ReadStandardInput = () => $"(delete) {new string('0', 40)} refs/heads/cart {new string('a', 40)}\n";

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("hook", "pre-push", "origin", "https://github.com/contoso/app.git"), host.Output);
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task PrePush_Should_AskGitHubWhetherTheRemoteIsPublic_OnlyForAMarkedLine()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        var github = new GitHub(HttpStatusCode.NotFound, "{}");
        host.Services.Http = github;

        Assert.AreEqual(CliApp.ExitOk, await PrePushAsync(host, repository, "origin", "https://github.com/contoso/app.git"), host.Output);
        Assert.IsEmpty(github.Asked, "Nothing in this push depends on it.");

        Write(repository, "Board.razor", $"@* {marker} *@\n");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-m", "Board");

        Assert.AreEqual(CliApp.ExitOk, await PrePushAsync(host, repository, "origin", "https://jane:secret@github.com/contoso/app.git"), host.Output);
        CollectionAssert.AreEqual(new[] { "https://api.github.com/repos/contoso/app" }, github.Asked);

        // Made public a moment later
        host.Services.Http = new GitHub(HttpStatusCode.OK, """{ "private": false }""");
        Assert.AreEqual(CliApp.ExitCheckFailed, await PrePushAsync(host, repository, "origin", "git@github.com:Contoso/App.git"), host.Output);
        Assert.IsFalse(host.FlatOutput.Contains("secret", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task PrePush_Should_TakeARemoteNoOneAnswersForAsPublic()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        Write(repository, "Board.razor", $"@* {marker} *@\n");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-m", "Board");

        // The tests' own handler answers nothing, as when github.com can't be reached
        Assert.AreEqual(CliApp.ExitCheckFailed, await PrePushAsync(host, repository, "origin", "https://github.com/contoso/app.git"), host.Output);
        Assert.AreEqual(CliApp.ExitCheckFailed, await PrePushAsync(host, repository, "origin", "https://git.contoso.com/contoso/app.git"), host.Output);
        Assert.IsTrue(host.FlatOutput.IndexOf("git config remote.origin.public false", StringComparison.Ordinal) is var answer and > 0 && answer < host.FlatOutput.IndexOf("git reset --soft", StringComparison.Ordinal), $"The short way out comes first: {host.FlatOutput}");
    }

    [TestMethod]
    public async Task Hooks_Should_StopACommitAndAPushThroughGit()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        var remote = await CreateRemoteAsync(host, repository);
        await UseTheTemplatesHooksAsync(repository);
        var path = $"{BuiltBit()}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";

        Write(repository, ".env", "OpenAI__ApiKey=local");
        await GitAsync(repository, "add", "-A");
        var commit = await GitWithAsync(host, repository, path, "commit", "-m", "Keys");

        Assert.AreNotEqual(0, commit.ExitCode, commit.Output);
        StringAssert.Contains(commit.Output, ".env");

        await GitAsync(repository, "rm", "-q", "--cached", ".env");
        Write(repository, "Board.razor", $"@* {marker} *@\n");
        await GitAsync(repository, "add", "Board.razor");
        Assert.AreEqual(0, (await GitWithAsync(host, repository, path, "commit", "-m", "Board")).ExitCode);

        var push = await GitWithAsync(host, repository, path, "push", "origin", "main");

        Assert.AreNotEqual(0, push.ExitCode, push.Output);
        StringAssert.Contains(push.Output, "git config remote.origin.public false", "The command that tells bit the remote isn't public.");
        StringAssert.Contains(push.Output, "Board.razor:1");
        Assert.AreEqual("", (await GitAsync(remote, "branch", "--list", "main")).Trim(), "Nothing reached the remote.");

        await GitAsync(repository, "config", "remote.origin.public", "false");
        var allowed = await GitWithAsync(host, repository, path, "push", "origin", "main");

        Assert.AreEqual(0, allowed.ExitCode, allowed.Output);

        var logs = Path.Combine(host.Home, ".bitplatform", "logs");
        Assert.IsFalse(Directory.Exists(logs) && Directory.EnumerateFiles(logs).Any(), "bit hook keeps no log.");
        Assert.IsFalse($"{commit.Output}{push.Output}{allowed.Output}".Contains("telemetry", StringComparison.OrdinalIgnoreCase), "bit hook shows no telemetry notice.");
    }

    [TestMethod]
    public async Task Hooks_Should_LetGitGoOnWithoutABitThatHasBitHook()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        await CreateRemoteAsync(host, repository);
        await UseTheTemplatesHooksAsync(repository);

        // The PATH without any bit, so only the stand-ins below answer to it
        var withoutBit = string.Join(Path.PathSeparator, (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Where(folder => File.Exists(Path.Combine(folder, "bit")) is false && File.Exists(Path.Combine(folder, "bit.exe")) is false));

        Write(repository, ".env", "OpenAI__ApiKey=local");
        await GitAsync(repository, "add", "-A");
        var missing = await GitWithAsync(host, repository, withoutBit, "commit", "-m", "No bit");

        Assert.AreEqual(0, missing.ExitCode, missing.Output);
        StringAssert.Contains(missing.Output, "bit isn't on the PATH");
        StringAssert.Contains(missing.Output, "dotnet tool install --global Bit.Cli");

        // A git program whose PATH lacks the folder of .NET's global tools
        var tools = Path.Combine(host.Root, "user", ".dotnet", "tools");
        Write(tools, "bit", "#!/bin/sh\necho \"stopped by $1 $2\"\nexit 3\n");
        MakeExecutable(Path.Combine(tools, "bit"));
        Write(repository, "README.md", "# Contoso\n\nFrom the Dock.\n");
        var fromTheDock = await GitWithAsync(host, repository, withoutBit, Path.Combine(host.Root, "user"), ["commit", "-am", "From the Dock"]);
        Assert.AreNotEqual(0, fromTheDock.ExitCode, fromTheDock.Output);
        StringAssert.Contains(fromTheDock.Output, "stopped by hook pre-commit");

        // What bit 11.1.0-pre-02, which has no bit hook, answers
        var old = Directory.CreateDirectory(Path.Combine(host.Root, "old-bit")).FullName;
        Write(old, "bit", "#!/bin/sh\necho \"'hook' was not matched. Did you mean one of the following?\"\necho check\nexit 1\n");
        MakeExecutable(Path.Combine(old, "bit"));
        var olderBit = $"{old}{Path.PathSeparator}{withoutBit}";

        Write(repository, "README.md", "# Contoso\n\nOld bit.\n");
        var oldCommit = await GitWithAsync(host, repository, olderBit, "commit", "-am", "Old bit");
        var oldPush = await GitWithAsync(host, repository, olderBit, "push", "origin", "main");

        Assert.AreEqual(0, oldCommit.ExitCode, oldCommit.Output);
        Assert.AreEqual(0, oldPush.ExitCode, oldPush.Output);
        StringAssert.Contains(oldCommit.Output, "bit update");
        StringAssert.Contains(oldPush.Output, "bit update");
        Assert.IsFalse(oldCommit.Output.Contains("was not matched", StringComparison.Ordinal), "The old bit's own answer stays out of the way.");
    }

    [TestMethod]
    public async Task SetUp_Should_PointGitAtTheRepositorysHooks()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);

        var none = await GitHooks.SetUpAsync(host.Services, repository, CancellationToken.None);
        Assert.AreEqual(StepStatus.Skipped, none.Status, none.Detail);

        await UseTheTemplatesHooksAsync(repository, configure: false);
        var set = await GitHooks.SetUpAsync(host.Services, Path.Combine(repository, "src"), CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, set.Status, set.Detail + set.FollowUp);
        Assert.AreEqual(".githooks", (await GitAsync(repository, "config", "--local", "--get", "core.hooksPath")).Trim());

        var again = await GitHooks.SetUpAsync(host.Services, repository, CancellationToken.None);
        Assert.AreEqual(StepStatus.Succeeded, again.Status, "Its own hooks path isn't taken for another tool's.");

        // A worktree shares the setting, and runs its own branch's hooks
        var worktree = Path.Combine(host.Root, "Contoso.Worktrees", "cart");
        await GitAsync(repository, "worktree", "add", "-q", "-b", "cart", worktree);
        Assert.AreEqual(".githooks", (await GitAsync(worktree, "config", "--get", "core.hooksPath")).Trim());
    }

    [TestMethod]
    public async Task SetUp_Should_LeaveHooksTheRepositoryRunsAlone()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var repository = await CreateRepositoryAsync(host);
        await UseTheTemplatesHooksAsync(repository, configure: false);

        Write(repository, ".git/hooks/pre-push", "#!/bin/sh\ngit lfs pre-push \"$@\"\n");
        var lfs = await GitHooks.SetUpAsync(host.Services, repository, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, lfs.Status);
        StringAssert.Contains(lfs.Hint, "turns those off");
        StringAssert.Contains(lfs.Detail, "pre-push");
        StringAssert.Contains(lfs.FollowUp, "git config core.hooksPath .githooks");
        Assert.AreEqual("", (await GitWithAsync(host, repository, null, "config", "--local", "--get", "core.hooksPath")).Output.Trim());

        File.Delete(Path.Combine(repository, ".git", "hooks", "pre-push"));
        await GitAsync(repository, "config", "core.hooksPath", ".husky");
        var husky = await GitHooks.SetUpAsync(host.Services, repository, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, husky.Status);
        StringAssert.Contains(husky.Hint, "turns those off");
        Assert.AreEqual(".husky", (await GitAsync(repository, "config", "--get", "core.hooksPath")).Trim());
    }

    [TestMethod]
    public async Task NewProject_Should_CommitTheHooksAsExecutable()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var project = ProjectContext.At(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName, "Contoso");
        Write(project.Directory, "README.md", "# Contoso");
        await UseTheTemplatesHooksAsync(project.Directory, configure: false, makeExecutable: false);

        var result = await new ProjectSteps(host.Services, project).GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        var modes = (await GitAsync(project.Directory, "ls-files", "-s", "--", ".githooks")).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ')[0]).ToArray();
        CollectionAssert.AreEqual(new[] { "100755", "100755" }, modes);
    }

    /// <summary>A made-up value of each kind, put together here so that this file holds none.</summary>
    [TestMethod]
    [DataRow("an AWS access key", "AKIA", 16)]
    [DataRow("a GitHub token", "gho_", 36)]
    [DataRow("a GitHub token", "github_pat_{22}_", 59)]
    [DataRow("a GitLab token", "glpat-", 20)]
    [DataRow("a GitLab token", "glpat-{44}.01.", 9)]
    [DataRow("a Slack token", "xoxb-1234567890-", 24)]
    [DataRow("a Slack token", "xapp-1-A0123456789-1234567890-", 64)]
    [DataRow("an OpenAI API key", "sk-proj-{20}T3BlbkFJ", 20)]
    [DataRow("an Anthropic API key", "sk-ant-api03-", 93)]
    [DataRow("an Anthropic API key", "sk-ant-oat01-", 95)]
    [DataRow("a Google API key", "AIza", 35)]
    [DataRow("a Google OAuth client secret", "GOCSPX-", 28)]
    [DataRow("a Stripe live key", "sk_live_", 24)]
    [DataRow("an Azure Storage account key", "AccountKey=", 86, "==")]
    [DataRow("an npm token", "npm_", 36)]
    [DataRow("a NuGet API key", "oy2", 43)]
    [DataRow("a SendGrid API key", "SG.{22}.", 43)]
    [DataRow("a Hugging Face token", "hf_", 34)]
    [DataRow("a Telegram bot token", "123456789:AA", 33)]
    [DataRow("a private key", "-----BEGIN {KEY}-----\\n", 64)]
    [DataRow("a private key", "-----BEGIN RSA {KEY}-----\\\\r\\\\n", 64)]
    [DataRow("a private key", "-----BEGIN {KEY}----- ", 64)]
    [DataRow("a private key", "-----BEGIN {KEY}-----", 64)]
    public void Secret_Should_NameEachKind(string kind, string start, int length, string end = "")
    {
        Assert.AreEqual(kind, HookRules.Secret($"  \"Key\": \"{Value(int.MaxValue)}\","));
        Assert.IsNull(HookRules.Secret($"  \"Key\": \"{Value(int.MaxValue)}\", // gitleaks:allow"));
        Assert.IsNull(HookRules.Secret($"  \"Key\": \"{Value(5)}\","), "One that is too short is no token.");

        string Value(int most)
        {
            string Fill(int count) => new(kind is "an AWS access key" ? 'A' : 'a', Math.Min(count, most));
            var head = start.Replace("{KEY}", $"{"PRIVATE"} KEY", StringComparison.Ordinal);
            return System.Text.RegularExpressions.Regex.Replace(head, @"\{(\d+)\}", m => Fill(int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))) + Fill(length) + end;
        }
    }

    [TestMethod]
    public void Allowlist_Should_ReadThePathsOfGitleaksAllowlists()
    {
        using var host = new TestHost();
        Write(host.WorkingDirectory, ".gitleaks.toml", """"
            [extend]
            useDefault = true

            [[rules]]
            id = "contoso"
            [rules.allowlist]
            paths = ['''(^|/)rules-only\.txt$''']

            [allowlist]
            description = "Values for a developer's machine only"
            paths = [
                '''(^|/)appsettings\.Development\.json$''', # the local containers' passwords
                "(^|/)AppCertificate\\.key$",
                '''(^|/)fixtures/[a-z]+\.json$''',
                """(^|/)samples/.*\\.txt$""",
            ]
            """");

        var allowlist = HookRules.Allowlist(host.WorkingDirectory);

        Assert.IsTrue(HookRules.IsAllowed(allowlist, "src/Server/Contoso.Server.Api/appsettings.Development.json"));
        Assert.IsTrue(HookRules.IsAllowed(allowlist, "src/Server/Contoso.Server.Api/AppCertificate.key"));
        Assert.IsTrue(HookRules.IsAllowed(allowlist, "tests/fixtures/keys.json"));
        Assert.IsTrue(HookRules.IsAllowed(allowlist, "docs/samples/token.txt"));
        Assert.IsFalse(HookRules.IsAllowed(allowlist, "src/Server/Contoso.Server.Api/appsettings.json"));
        Assert.IsFalse(HookRules.IsAllowed(allowlist, "docs/rules-only.txt"), "A rule's own allowlist is that rule's alone.");
        Assert.IsEmpty(HookRules.Allowlist(Path.Combine(host.Root, "home")));
    }

    [TestMethod]
    public void Template_Should_HoldNothingTheHooksStop()
    {
        var root = Path.GetDirectoryName(Path.GetDirectoryName(TestHost.RepositoryFile(".githooks", "pre-commit"))!)!;
        var directory = Path.Combine(root, "src", "Boilerplate", "Bit.Boilerplate");
        var allowlist = HookRules.Allowlist(directory);
        var scan = new HookScan(allowlist);
        var stopped = new List<string>();

        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(directory, file).Replace('\\', '/');

            if (relative.Split('/').Any(part => part is "bin" or "obj" or "node_modules" or ".vs" or "TestResults" or ".playwright-mcp" or "aspire-output") || relative is ".env")
                continue;

            if (HookRules.IsAllowed(allowlist, relative) is false && HookRules.ForbiddenPath(relative) is { } reason)
            {
                stopped.Add($"{relative}: {reason}");
            }

            if (new FileInfo(file).Length > HookRules.MaxFileSize)
            {
                stopped.Add($"{relative}: {HookRules.TooLarge(new FileInfo(file).Length)}");
            }

            var lines = File.ReadAllLines(file);

            if (lines.Any(line => line.Contains('\0', StringComparison.Ordinal)))
                continue;

            scan.Read("diff --git");
            scan.Read($"+++ b/{relative}");
            scan.Read($"@@ -0,0 +1,{lines.Length} @@");

            foreach (var line in lines)
            {
                scan.Read("+" + line);
            }
        }

        stopped.AddRange(scan.Secrets.Concat(scan.Private).Select(finding => $"{finding.Path}:{finding.Line}: {finding.Reason}"));
        Assert.IsEmpty(stopped, string.Join('\n', stopped));
    }

    private static async Task<int> PrePushAsync(TestHost host, string repository, string remote, string url)
    {
        var head = (await GitAsync(repository, "rev-parse", "HEAD")).Trim();
        var pushed = await GitWithAsync(host, repository, null, "rev-parse", "--verify", "-q", $"refs/remotes/{remote}/main");
        var old = pushed.Succeeded ? pushed.Output.Trim() : new string('0', head.Length);

        host.Services.ReadStandardInput = () => $"refs/heads/main {head} refs/heads/main {old}\n";
        return await host.RunAsync("hook", "pre-push", remote, url);
    }

    /// <summary>
    /// The folder of the bit this build made, which git's hooks find on the PATH. Not the copy beside the tests, which runs
    /// on their dependencies.
    /// </summary>
    private static string BuiltBit()
    {
        var root = Path.GetDirectoryName(Path.GetDirectoryName(TestHost.RepositoryFile(".githooks", "pre-commit"))!)!;
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var bin = new DirectoryInfo(Path.Combine(root, "src", "Cli", "Bit.Cli", "bin", configuration));

        if (bin.Exists is false || bin.EnumerateFiles("bit.dll", SearchOption.AllDirectories).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault() is not { } bit)
        {
            Assert.Inconclusive($"bit isn't built in {bin.FullName}.");
            return "";
        }

        return bit.DirectoryName!;
    }

    private static async Task<string> CreateRepositoryAsync(TestHost host)
    {
        var repository = host.WorkingDirectory;
        await GitAsync(repository, "init", "-q", "-b", "main");
        await GitAsync(repository, "config", "core.autocrlf", "false");
        Write(repository, "README.md", "# Contoso\n");
        Write(repository, "src/Contoso.slnx", "<Solution />\n");
        await GitAsync(repository, "add", "-A");
        await GitAsync(repository, "commit", "-q", "-m", "First");
        return repository;
    }

    private static async Task<string> CreateRemoteAsync(TestHost host, string repository)
    {
        var remote = Path.Combine(host.Root, "remote.git").Replace('\\', '/');
        await GitAsync(host.Root, "init", "-q", "--bare", "-b", "main", remote);
        await GitAsync(repository, "remote", "add", "origin", remote);
        return remote;
    }

    /// <summary>The template's .githooks in the repository, as a project bit new makes has them, and git pointed at them.</summary>
    private static async Task UseTheTemplatesHooksAsync(string repository, bool configure = true, bool makeExecutable = true)
    {
        var root = Path.GetDirectoryName(Path.GetDirectoryName(TestHost.RepositoryFile(".githooks", "pre-commit"))!)!;
        Directory.CreateDirectory(Path.Combine(repository, GitHooks.Folder));

        foreach (var shim in GitHooks.Shims)
        {
            File.WriteAllText(Path.Combine(repository, GitHooks.Folder, shim), File.ReadAllText(Path.Combine(root, "src", "Boilerplate", "Bit.Boilerplate", GitHooks.Folder, shim)).ReplaceLineEndings("\n"));
        }

        if (makeExecutable)
        {
            GitHooks.MakeExecutable(repository);
        }

        if (configure)
        {
            await GitAsync(repository, "config", "core.hooksPath", GitHooks.Folder);
        }
    }

    private static void MakeExecutable(string file)
    {
        if (OperatingSystem.IsWindows() is false)
        {
            File.SetUnixFileMode(file, File.GetUnixFileMode(file) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
        }
    }

    private static void Write(string folder, string relativePath, string content)
    {
        var path = Path.Combine(folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static async Task<string> GitAsync(string folder, params string[] arguments)
    {
        using var host = new TestHost(variables: GitIdentity.RealPath());
        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder });
        Assert.IsTrue(result.Succeeded, $"git {string.Join(' ', arguments)}: {result.Output}");
        return result.Output;
    }

    /// <summary>git with the PATH its hooks see, and bit's home in the test's own folder.</summary>
    private static Task<ProcessResult> GitWithAsync(TestHost host, string folder, string? path, params string[] arguments) => GitWithAsync(host, folder, path, host.Home, arguments);

    private static Task<ProcessResult> GitWithAsync(TestHost host, string folder, string? path, string home, string[] arguments)
    {
        // The user's own bit in ~/.dotnet/tools isn't one of the test's
        var environment = new Dictionary<string, string?> { ["BIT_CLI_HOME"] = host.Home, ["HOME"] = home };

        if (path is not null)
        {
            environment["PATH"] = path;
        }

        return new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder, Environment = environment, Timeout = TimeSpan.FromMinutes(2) });
    }

    private sealed class GitHub(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!.ToString());
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
