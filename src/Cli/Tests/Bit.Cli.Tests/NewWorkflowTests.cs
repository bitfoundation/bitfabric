using System.IO.Compression;
using Bit.Cli.Commands;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class NewWorkflowTests
{
    [TestMethod]
    public async Task NoSetup_Should_CreateTheProjectAndLeaveTheRestToBitSetup()
    {
        using var host = new TestHost(HostOs.Linux);
        var package = FakeTemplatePackage(host);
        GeneratesProjects(host);

        var exitCode = await host.RunAsync("new", "Contoso", "--template-package", package, "--yes", "--no-setup", "--no-git", "--no-trust");

        Assert.AreEqual(0, exitCode, host.Output);
        Assert.IsTrue(File.Exists(Path.Combine(host.WorkingDirectory, "Contoso", "src", "Server", "Contoso.Server.Api", "AppCertificate.key")));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "workload" or "restore" or "build" or "dnx"), Calls(host));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "git" or "node" or "docker" or "aspire"), Calls(host));
        CollectionAssert.AreEqual(new[] { "format whitespace --folder ." }, host.Runner.Calls.Select(c => string.Join(' ', c.Arguments)).Where(c => c.StartsWith("format", StringComparison.Ordinal)).ToArray(), "The project's CI checks the white space, and the rest of the style needs the packages.");
        StringAssert.Contains(host.FlatOutput, "cd Contoso then bit setup");
        StringAssert.Contains(host.FlatOutput, "cd Contoso then bit run");
        Assert.DoesNotContain("Sign in", host.Output, "The project's README names no password.");
        Assert.IsTrue(File.Exists(Path.Combine(host.WorkingDirectory, "Contoso", "Contoso.slnx")));
    }

    [TestMethod]
    public async Task NoSetup_Should_LeaveVsCodeAloneUnlessIdeNamesIt()
    {
        foreach (var (ide, opens) in new[] { (Array.Empty<string>(), false), (["--ide", "code"], true) })
        {
            using var host = new TestHost(HostOs.Linux);
            host.Runner.Executables["code"] = typeof(TestHost).Assembly.Location;
            GeneratesProjects(host);

            Assert.AreEqual(0, await host.RunAsync(["new", "Contoso", "--template-package", FakeTemplatePackage(host), "--yes", "--no-setup", "--no-git", "--no-trust", .. ide]), host.Output);
            Assert.AreEqual(opens, host.Output.Contains("VS Code", StringComparison.Ordinal), host.Output);
        }
    }

    [TestMethod]
    public async Task AnOptionBitDoesntOffer_Should_ReachDotnetNewAfterABareYesNoOption()
    {
        CollectionAssert.AreEqual(new[] { "--module", "Admin", "--multitenant", "true", "--appInsights", "true", "--cloudflare", "true", "--ads", "true", "--helpUrl", "https://help.contoso.com" },
            await TemplateArgumentsAsync("Contoso", "--module", "Admin", "--multitenant", "--appInsights", "--ads", "--cloudflare", "--helpUrl", "https://help.contoso.com"));

        CollectionAssert.AreEqual(new[] { "--cloudflare", "true", "--ads", "true", "--helpUrl=https://help.contoso.com" },
            await TemplateArgumentsAsync("Contoso", "--cloudflare", "--helpUrl=https://help.contoso.com", "--ads"));

        CollectionAssert.AreEqual(new[] { "--cloudflare", "true", "--helpUrl" }, await TemplateArgumentsAsync("--cloudflare", "--helpUrl", "Contoso"));
        CollectionAssert.AreEqual(new[] { "--cloudflare", "true" }, await TemplateArgumentsAsync("Contoso", "--cloudflare", "-p:EnforceCodeStyleInBuild=true"));
        CollectionAssert.AreEqual(new[] { "--cloudflare", "false", "--ads", "true", "--helpUrl" }, await TemplateArgumentsAsync("Contoso", "--cloudflare", "false", "--helpUrl", "--ads", "true"));

        using var host = new TestHost(HostOs.Linux);
        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--cloudflare", "maybe", "--yes", "--no-setup"), host.Output);
        StringAssert.Contains(host.FlatOutput, "maybe");
    }

    [TestMethod]
    [DataRow("--github-repo --no", "--no")]
    [DataRow("--redis --no", "--no")]
    [DataRow("--database PostgreSQL --no", "--no")]
    [DataRow("--previewOption true", "--previewOption")]
    public async Task AnOptionNeitherBitNorTheTemplateHas_Should_StopBitNewBeforeItChangesAnything(string arguments, string unknown)
    {
        using var host = new TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync(["new", "Contoso", .. arguments.Split(' '), "--template-package", FakeTemplatePackage(host), "--yes"]), host.Output);
        StringAssert.Contains(host.FlatOutput, unknown);
        Assert.IsEmpty(host.Runner.Calls, Calls(host));
    }

    [TestMethod]
    [DataRow("Contoso Shop", "Try: bit new ContosoShop")]
    [DataRow("Contoso --github-repo maybe", "'maybe'")]
    [DataRow("Contoso --offlinedb yes", "Write it --offlineDb.")]
    [DataRow("Contoso --database", "--database needs a value: SqlServer")]
    [DataRow("Contoso --apiServerUrl", "--apiServerUrl needs a value.")]
    [DataRow("Contoso --ide idea", "'idea'")]
    [DataRow("Contoso --output", "--output needs a folder")]
    [DataRow("Contoso --template-version 9", "'9' isn't a bit Boilerplate version")]
    [DataRow("Contoso --tools nodejs", "There's no tool called 'nodejs'")]
    public async Task ACommandLineThatCantWork_Should_BeRefusedBeforeAnythingRuns(string arguments, string reason)
    {
        using var host = new TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync(["new", .. arguments.Split(' '), "--yes"]), host.Output);
        StringAssert.Contains(host.FlatOutput, reason);
        Assert.IsEmpty(host.Runner.Calls, Calls(host));
    }

    [TestMethod]
    public async Task ATemplatePackageThatIsntThere_Should_BeRefusedBeforeAnythingRuns()
    {
        using var host = new TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--template-package", "missing.nupkg", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "There's no template package or folder at");
        Assert.IsEmpty(host.Runner.Calls, Calls(host));
    }

    [TestMethod]
    public async Task APlaceThatIsTaken_Should_SayWhatIsThere()
    {
        using var host = new TestHost(HostOs.Linux);
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "Notes"), "");
        var contoso = Path.Combine(host.WorkingDirectory, "Contoso");
        WriteProject(contoso, "Contoso");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Notes", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "is a file");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "already exists and isn't empty");

        File.WriteAllText(Path.Combine(contoso, "bit.json"), $$"""{ "projectId": "{{Guid.NewGuid()}}" }""");
        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "already has the project Contoso. bit setup in that folder");
        Assert.IsEmpty(host.Runner.Calls, Calls(host));
    }

    [TestMethod]
    public async Task TheEmptyCloneOfANewRepository_Should_BecomeTheProjectsFolder()
    {
        using var host = new TestHost(HostOs.Linux);
        GeneratesProjects(host);
        var clone = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Directory.CreateDirectory(Path.Combine(clone, ".git"));

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--yes", "--no-setup", "--no-git", "--no-trust"), host.Output);
        Assert.IsTrue(File.Exists(Path.Combine(clone, "Contoso.slnx")), host.Output);
    }

    [TestMethod]
    public async Task AFolderInOneDrive_Should_GiveOneWarning()
    {
        using var outside = new TestHost(HostOs.Linux);
        await outside.RunAsync("new", "Contoso", "--dry-run", "--yes");
        Assert.DoesNotContain("OneDrive", outside.FlatOutput);

        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["OneDrive"] = outside.Root });
        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "-o", Path.Combine(outside.Root, "Contoso"), "--dry-run", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "is in OneDrive");
    }

    [TestMethod]
    public async Task ThePlan_Should_NameTheTimeTheHooksAndAndroidsLicense()
    {
        using var host = new TestHost(HostOs.Linux);

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--platforms", "android", "--dry-run", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "ten minutes or more");
        StringAssert.Contains(host.FlatOutput, "git hooks");
        StringAssert.Contains(host.FlatOutput, "license terms");
    }

    [TestMethod]
    [DataRow("false", true)]
    [DataRow("true", false)]
    public async Task NewInADevContainer_Should_LeaveOpeningTheFolderToIt(string devContainer, bool opens)
    {
        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["DEVCONTAINER"] = devContainer });
        host.Runner.Executables["code"] = typeof(TestHost).Assembly.Location;

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--dry-run", "--yes"), host.Output);
        Assert.AreEqual(opens, host.FlatOutput.Contains("VS Code extensions", StringComparison.Ordinal), host.Output);
    }

    [TestMethod]
    public async Task YesNoOneAndZero_Should_SetBitNewsOwnYesNoOptions_AsTheTemplatesOptionsTakeThem()
    {
        CollectionAssert.AreEqual(new[] { "--cloudflare", "false" }, await TemplateArgumentsAsync("Contoso", "--github-repo", "no", "--cloudflare", "no"));
        CollectionAssert.AreEqual(new[] { "--cloudflare", "true" }, await TemplateArgumentsAsync("Contoso", "--github-repo", "0", "--cloudflare", "yes"));

        foreach (var on in new[] { "yes", "1", "YES" })
        {
            using var host = new TestHost(HostOs.Linux);
            Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--github-repo", on, "--no-git", "--template-package", FakeTemplatePackage(host), "--yes"), host.Output);
            StringAssert.Contains(host.FlatOutput, "--no-git", "--github-repo is on, so it clashes with --no-git.");
        }
    }

    /// <summary>What bit new hands dotnet new after the project's name and folder, for these arguments.</summary>
    private static async Task<List<string>> TemplateArgumentsAsync(params string[] arguments)
    {
        using var host = new TestHost(HostOs.Linux);
        GeneratesProjects(host);

        Assert.AreEqual(0, await host.RunAsync(["new", .. arguments, "--template-package", FakeTemplatePackage(host), "--yes", "--no-setup", "--no-git", "--no-trust"]), host.Output);

        var create = host.Runner.Calls.Single(c => c.Arguments.Take(2).SequenceEqual(["new", "bit-bp"])).Arguments.ToList();
        return create[(create.IndexOf("--debug:custom-hive") + 2)..];
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TheSudoPassword_Should_BeAskedOnceBeforeTheFirstStep(bool given)
    {
        using var host = new TestHost(HostOs.Linux, prompter: new ScriptedPrompter());
        host.AllToolsInstalled();
        GeneratesProjects(host);
        host.Runner.NotFound("git");
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.AsksForASudoPassword(given);

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--no-git", "--no-trust", "--no-run", "--no-open"), host.Output);

        var calls = host.Runner.Calls.Select(c => c.CommandLine).ToList();
        Assert.HasCount(1, calls.Where(call => call is "sudo -v"), Calls(host));
        Assert.IsLessThan(calls.FindIndex(call => call.Contains("new bit-bp", StringComparison.Ordinal)), calls.IndexOf("sudo -v"), Calls(host));
        Assert.AreEqual(given, calls.Any(call => call.Contains("apt-get install -y git", StringComparison.Ordinal)), Calls(host));
        StringAssert.Contains(host.FlatOutput, "for: Git, Chromium's system libraries.");
        StringAssert.Contains(host.FlatOutput, "sudo playwright install-deps chromium");
        Assert.IsNull(host.Services.Sudo, "Nothing renews sudo once the steps that need it are over.");
    }

    [TestMethod]
    public async Task AFolderBitCantWriteTo_Should_GiveWayToSourceReposInTheHomeFolder()
    {
        if (Environment.UserName is "root")
            return;

        using var host = new TestHost();
        var package = FakeTemplatePackage(host);
        GeneratesProjects(host);
        var expected = Path.Combine(host.Home, "source", "repos", "Contoso");
        int exitCode;

        using (DenyWrites(host.WorkingDirectory))
        {
            exitCode = await host.RunAsync("new", "Contoso", "--template-package", package, "--yes", "--no-setup", "--no-git", "--no-trust");
        }

        Assert.AreEqual(0, exitCode, host.Output);
        Assert.IsTrue(File.Exists(Path.Combine(expected, "Contoso.slnx")), host.Output);
        StringAssert.Contains(host.FlatOutput, $"cd {expected}", "A path relative to the folder bit couldn't use would walk out of it first.");
    }

    [TestMethod]
    public async Task ASystemFolder_Should_GiveWayToSourceReposInTheHomeFolder()
    {
        using var host = new TestHost(HostOs.Windows, new Dictionary<string, string> { ["SystemRoot"] = Path.GetTempPath() });

        var exitCode = await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--dry-run", "--yes");

        Assert.AreEqual(0, exitCode, host.Output);
        StringAssert.Contains(host.FlatOutput, Path.Combine(host.Home, "source", "repos", "Contoso"));
    }

    [TestMethod]
    public async Task ASystemFolderTypedWithO_Should_BeRefused()
    {
        var windows = Path.Combine(Path.GetTempPath(), "Windows");
        using var host = new TestHost(HostOs.Windows, new Dictionary<string, string> { ["SystemRoot"] = windows });

        var exitCode = await host.RunAsync("new", "Contoso", "-o", Path.Combine(windows, "Contoso"), "--yes");

        Assert.AreEqual(CliApp.ExitUsage, exitCode, host.Output);
        StringAssert.Contains(host.FlatOutput, "is a system folder");
        Assert.IsEmpty(host.Runner.Calls, Calls(host));
    }

    [TestMethod]
    public async Task Setup_Should_AddTheInitialMigrationThatNoSetupLeftOut()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        GeneratesProjects(host);
        host.Runner.LacksWorkloads();
        var project = Path.Combine(host.WorkingDirectory, "Contoso");

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--yes", "--no-setup", "--no-git", "--no-trust"), host.Output);
        Assert.AreEqual(0, await host.RunAsync("setup", project, "--yes", "--no-run"), host.Output);

        var dotnetCalls = host.Runner.Calls.Where(c => c.FileName is "dotnet").Select(c => string.Join(' ', c.Arguments)).ToList();
        var restore = dotnetCalls.FindIndex(call => call.StartsWith("restore", StringComparison.Ordinal));
        var migration = dotnetCalls.FindIndex(call => call.Contains("migrations add Initial", StringComparison.Ordinal));

        Assert.IsTrue(restore >= 0 && migration > restore, string.Join(Environment.NewLine, dotnetCalls));

        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(project, "src", "Server", "Contoso.Server.Api", "Infrastructure", "Data", "Migrations")).FullName, "Initial.cs"), "");

        Assert.AreEqual(0, await host.RunAsync("setup", project, "--yes", "--no-run"), host.Output);
        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments.Contains("Initial")), Calls(host));
    }

    [TestMethod]
    public async Task EveryStep_Should_RunInOrderEvenWhenOneFails()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        var package = FakeTemplatePackage(host);
        GeneratesProjects(host);
        host.Runner.LacksWorkloads();
        host.Runner.On("dotnet", "build Contoso.Web.slnf", 1, "App.razor.cs(3,5): error CS0103: The name 'Shop' does not exist in the current context");

        var exitCode = await host.RunAsync("new", "Contoso", "--template-package", package, "--yes", "--no-git", "--no-trust");

        Assert.AreEqual(CliApp.ExitFailed, exitCode, host.Output);
        StringAssert.Contains(host.FlatOutput, "Contoso isn't ready yet, 1 step failed");

        var order = new[] { "new install", "new bit-bp", FakeWorkloads.Check, "restore", "build Contoso.Web.slnf", "dnx dotnet-ef", "format style Contoso.slnx", "format whitespace --folder ." };
        var dotnetCalls = host.Runner.Calls.Where(c => c.FileName is "dotnet").Select(c => string.Join(' ', c.Arguments)).ToList();
        var positions = order.Select(step => dotnetCalls.FindIndex(call => call.Contains(step, StringComparison.Ordinal))).ToArray();

        CollectionAssert.DoesNotContain(positions, -1, string.Join(Environment.NewLine, dotnetCalls));
        CollectionAssert.AreEqual(positions.Order().ToArray(), positions, string.Join(Environment.NewLine, dotnetCalls));
    }

    [TestMethod]
    public async Task ARestoreThatFails_Should_EndTheStepsThatNeedThePackages()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        GeneratesProjects(host);
        host.Runner.On("dotnet", "restore", 1, "Contoso.Web.slnf : error NU1301: Unable to load the service index for source https://nuget.contoso.local/v3/index.json.");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--yes", "--no-git", "--no-trust"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "aspire" && c.Arguments[0] is "start" || c.Arguments.FirstOrDefault() is "build" or "dnx"), Calls(host));
        StringAssert.Contains(host.FlatOutput, "To finish Couldn't restore NuGet packages: cd Contoso bit setup");
    }

    [TestMethod]
    [DataRow("new bit-bp", "To try again bit new Contoso --yes")]
    [DataRow("restore", "To finish cd Contoso bit setup")]
    public async Task ACanceledRun_Should_SayHowToGoOn(string during, string goOn)
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        GeneratesProjects(host);
        using var cancel = new CancellationTokenSource();
        host.Runner.OnAsync("dotnet", during, async (_, token) =>
        {
            await cancel.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
            return new ProcessResult { ExitCode = 0 };
        });

        var request = new NewRequest { Name = "Contoso", TemplatePackage = FakeTemplatePackage(host), Yes = true, NoGit = true, NoTrust = true, Arguments = ["new", "Contoso", "--yes"] };

        await Assert.ThrowsAsync<OperationCanceledException>(() => new NewWorkflow(host.Services).RunAsync(request, cancel.Token));
        StringAssert.Contains(host.FlatOutput, goOn);
    }

    [TestMethod]
    public async Task GitHubRepo_Should_SignInBeforeTheLongStepsAndFailWithoutARepository()
    {
        using var host = new TestHost(HostOs.Linux, prompter: new ScriptedPrompter());
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        host.Runner.Executables["gh"] = "gh";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        host.Runner.On("gh", "auth status", 1, "You are not logged into any GitHub hosts.");
        host.Runner.On("gh", "auth login", 1);
        GeneratesProjects(host);

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--yes", "--no-setup", "--no-trust", "--github-repo"), host.Output);

        AssertInOrder(host, ["auth login", "new bit-bp"]);
        Assert.AreEqual(2, host.FlatOutput.Split("gh auth login --web").Length, "It's named once: " + host.Output);
    }

    [TestMethod]
    public async Task ARefusalOfDotnetNew_Should_BeShownWithItsReasonAndNothingAfterIt()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.On("dotnet", "new bit-bp", 127, "Error: Invalid option(s):\n--shop\n   '--shop' is not a valid option\n\nFor more information, run:\n   dotnet new bit-bp -h");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--yes", "--no-tools"), host.Output);

        StringAssert.Contains(host.FlatOutput, "'--shop' is not a valid option");
        Assert.DoesNotContain("exit code", host.FlatOutput);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "git" && c.Arguments.FirstOrDefault() is "init" or "add"), Calls(host));
        Assert.DoesNotContain("the project wasn't created", host.FlatOutput);
        StringAssert.Contains(host.FlatOutput, "To try again bit new Contoso --template-package");
    }

    [TestMethod]
    public async Task WithoutARun_TheWebApp_Should_StillBeBuiltBeforeTheNativeApps()
    {
        using var host = new TestHost(HostOs.Linux);
        var package = FakeTemplatePackage(host);
        GeneratesProjects(host);

        var exitCode = await host.RunAsync("new", "Contoso", "--template-package", package, "--yes", "--no-git", "--no-trust", "--no-tools", "--no-run", "--platforms", "android");

        Assert.AreEqual(0, exitCode, host.Output);
        AssertInOrder(host, [
            "workload install wasm-tools",
            "restore Contoso.Web.slnf",
            "build Contoso.Web.slnf",
            "dnx dotnet-ef",
            "format style Contoso.slnx",
            "workload install maui-android",
            "build src/Client/Contoso.Client.Maui/Contoso.Client.Maui.csproj -t:InstallAndroidDependencies",
            "restore Contoso.slnx",
            "build src/Client/Contoso.Client.Maui/Contoso.Client.Maui.csproj",
            "build src/Client/Contoso.Client.Windows/Contoso.Client.Windows.csproj"
        ]);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "run" || c.FileName is "aspire"), Calls(host));
        Assert.IsFalse(host.Runner.Calls.Any(c => string.Join(' ', c.Arguments) is "build Contoso.slnx"), "The whole solution isn't built again: " + Calls(host));
        Assert.IsEmpty(host.Runner.Detached);
    }

    [TestMethod]
    public async Task New_Should_OpenVsCodeBeforeTheFirstStart()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.Executables["code"] = typeof(TestHost).Assembly.Location;
        var package = FakeTemplatePackage(host);
        host.Runner.On("dotnet", "new bit-bp", spec =>
        {
            var directory = spec.Arguments[spec.Arguments.ToList().IndexOf("--output") + 1];
            WriteProject(directory, "Contoso");
            WriteAppHost(directory, "Contoso");
            return new ProcessResult { ExitCode = 0 };
        });

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-package", package, "--yes", "--no-git", "--no-tools", "--no-browsers", "--platforms", "android"), host.Output);

        AssertInOrder(host, [
            "build Contoso.Web.slnf",
            "format style Contoso.slnx",
            "--disable-workspace-trust",
            "start --apphost",
            "stop --apphost",
            "workload install maui-android",
            "build src/Client/Contoso.Client.Maui/Contoso.Client.Maui.csproj"
        ]);
    }

    [TestMethod]
    public async Task Setup_Should_OpenVsCodeBeforeTheFirstStart()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.Executables["code"] = typeof(TestHost).Assembly.Location;
        var directory = Path.Combine(host.WorkingDirectory, "Contoso");
        WriteProject(directory, "Contoso");
        WriteAppHost(directory, "Contoso");

        Assert.AreEqual(0, await host.RunAsync("setup", directory, "--yes", "--no-tools", "--no-browsers", "--platforms", "android"), host.Output);

        AssertInOrder(host, [
            "workload install wasm-tools",
            "restore Contoso.Web.slnf",
            "build Contoso.Web.slnf",
            "--disable-workspace-trust",
            "start --apphost",
            "stop --apphost",
            "workload install maui-android",
            "restore Contoso.slnx",
            "build src/Client/Contoso.Client.Maui/Contoso.Client.Maui.csproj",
            "build src/Client/Contoso.Client.Windows/Contoso.Client.Windows.csproj"
        ]);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "run"), "Only the project starts: " + Calls(host));
    }

    [TestMethod]
    public async Task Setup_Should_StartTheProjectOnceAndEndEvenAtATerminal()
    {
        using var host = new TestHost(HostOs.Linux, prompter: new ScriptedPrompter());
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.Executables["xdg-open"] = "xdg-open";
        var directory = Path.Combine(host.WorkingDirectory, "Contoso");
        WriteProject(directory, "Contoso");
        WriteAppHost(directory, "Contoso");

        Assert.AreEqual(0, await host.RunAsync("setup", directory, "--yes", "--no-tools", "--no-browsers", "--no-open"), host.Output);

        AssertInOrder(host, ["start --apphost", "stop --apphost"]);
        Assert.IsFalse(host.Runner.Detached.Any(d => d.FileName is "xdg-open"), "The IDE runs the project, so bit opens no browser.");
    }

    [TestMethod]
    public async Task SetupWithARepositoryAddress_Should_CloneItThenSetItUpTrustItAndOpenVsCode()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        ClonesProject(host, "Contoso");
        var directory = Path.Combine(host.WorkingDirectory, "Contoso");

        // Claude Code is installed, so its trust store is one the folder can be written into
        var claudeConfig = Path.Combine(host.Home, ".claude.json");
        File.WriteAllText(claudeConfig, "{}");

        Assert.AreEqual(0, await host.RunAsync("setup", "https://github.com/contoso/Contoso.git", "--yes", "--no-run", "--no-browsers"), host.Output);

        var clone = host.Runner.Calls.Single(c => c.FileName is "git" && c.Arguments.FirstOrDefault() is "clone");
        CollectionAssert.AreEqual(new[] { "clone", "https://github.com/contoso/Contoso.git", directory }, clone.Arguments.ToArray());
        Assert.AreEqual("0", clone.Environment!["GIT_TERMINAL_PROMPT"], "Nobody could answer git's prompt for a password here, so it fails rather than waits.");
        AssertInOrder(host, ["clone", "restore Contoso.Web.slnf", "build Contoso.Web.slnf", "--disable-workspace-trust"]);

        var projects = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(claudeConfig))!["projects"]!;

        foreach (var key in Trust.ClaudeCodeTrust.ProjectKeys(Trust.TrustWriter.NormalizeFolder(directory, host.Environment), host.Environment))
        {
            Assert.IsTrue(projects[key]!["hasTrustDialogAccepted"]!.GetValue<bool>(), key);
        }
    }

    [TestMethod]
    public async Task SetupWithoutTrust_Should_LeaveVsCodesWorkspaceTrustOn()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        ClonesProject(host, "Contoso");

        Assert.AreEqual(0, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes", "--no-run", "--no-browsers", "--no-trust"), host.Output);

        var open = host.Runner.Calls.Single(c => c.Arguments.Contains(Path.Combine(host.WorkingDirectory, "Contoso", "README.md")));
        CollectionAssert.DoesNotContain(open.Arguments.ToArray(), "--disable-workspace-trust", "A folder bit didn't trust keeps VS Code's own checks.");
    }

    [TestMethod]
    public async Task SetupInADevContainer_Should_LeaveOpeningTheFolderToIt()
    {
        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["DEVCONTAINER"] = "true" });
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        ClonesProject(host, "Contoso");

        Assert.AreEqual(0, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes", "--no-run", "--no-browsers"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("--disable-workspace-trust")), Calls(host));
    }

    [TestMethod]
    public async Task SetupWithTheAddressOfAProjectAlreadyCloned_Should_SetItUpWithoutCloningItAgain()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["git"] = "git";
        var directory = Path.Combine(host.WorkingDirectory, "Contoso");
        WriteProject(directory, "Contoso");
        host.Runner.On("git", "rev-parse --show-toplevel", 0, directory + "\n");
        host.Runner.On("git", "config --get remote.origin.url", 0, "git@github.com:Contoso/contoso.git\n");

        Assert.AreEqual(0, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes", "--no-tools", "--no-run", "--no-browsers", "--no-open"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "clone"), Calls(host));
    }

    [TestMethod]
    public async Task SetupWithAnAddress_Should_LeaveAFolderOfTheSameNameThatHoldsSomethingElse()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["git"] = "git";
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName, "notes.txt"), "");
        host.Runner.On("git", "rev-parse --show-toplevel", 128, "fatal: not a git repository (or any of the parent directories): .git");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "clone"), Calls(host));
    }

    /// <summary>git reads a folder inside a clone as part of that clone, origin and all, so only the clone's root counts.</summary>
    [TestMethod]
    public async Task SetupWithAnAddress_Should_LeaveAFolderInsideAnotherCloneOfTheSameRepository()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["git"] = "git";
        WriteProject(Path.Combine(host.WorkingDirectory, "Contoso"), "Contoso");
        host.Runner.On("git", "rev-parse --show-toplevel", 0, host.WorkingDirectory + "\n");
        host.Runner.On("git", "config --get remote.origin.url", 0, "https://github.com/contoso/Contoso.git\n");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "clone"), Calls(host));
    }

    [TestMethod]
    public async Task SetupWithAnAddressWithoutGit_Should_SayGitIsWhatItNeedsToCheckTheFolder()
    {
        using var host = new TestHost(HostOs.Linux);
        WriteProject(Path.Combine(host.WorkingDirectory, "Contoso"), "Contoso");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes"), host.Output);
    }

    [TestMethod]
    public async Task ARepositoryTheSignedInAccountCantRead_Should_StopTheSetupWithWhatToDo()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        host.Runner.Executables["gh"] = "gh";
        host.Runner.On("git", "clone", 128, "remote: Repository not found.\nfatal: repository 'https://github.com/contoso/Contoso/' not found");
        host.Runner.On("gh", "auth status --hostname github.com", 0, "github.com\n  ✓ Logged in to github.com account contoso");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes"), host.Output);

        Assert.IsTrue(host.Runner.Calls.Any(c => c.FileName is "gh" && string.Join(' ', c.Arguments) is "auth setup-git --hostname github.com"), "git is given the GitHub CLI's sign-in before access is blamed: " + Calls(host));
        Assert.AreEqual(2, host.Runner.Calls.Count(c => c.Arguments.FirstOrDefault() is "clone"), Calls(host));
        StringAssert.Contains(host.FlatOutput, "bit setup https://github.com/contoso/Contoso");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "restore" or "build"), "There's no project to set up: " + Calls(host));
    }

    [TestMethod]
    public async Task AGitHubCliSignInGitDoesntUseYet_Should_BeGivenToGitAndTheCloneTriedAgain()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        host.Runner.Executables["gh"] = "gh";
        host.Runner.On("gh", "auth status --hostname github.com", 0, "github.com\n  ✓ Logged in to github.com account contoso");
        var clones = 0;
        host.Runner.On("git", "clone", spec =>
        {
            if (++clones is 1)
                return new ProcessResult { ExitCode = 128, Output = "fatal: could not read Username for 'https://github.com': terminal prompts disabled" };

            WriteProject(spec.Arguments[^1], "Contoso");
            return new ProcessResult { ExitCode = 0 };
        });

        Assert.AreEqual(0, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes", "--no-run", "--no-browsers", "--no-open"), host.Output);

        AssertInOrder(host, ["clone", "auth setup-git --hostname github.com", "clone"]);
    }

    [TestMethod]
    public async Task AFailureASignInCantFix_Should_BeReportedAsItIs()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        host.Runner.Executables["gh"] = "gh";
        host.Runner.On("git", "clone", 128, "fatal: unable to access 'https://github.com/contoso/Contoso/': SSL certificate problem: unable to get local issuer certificate");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "gh" && c.Arguments.FirstOrDefault() is "auth"), Calls(host));
        StringAssert.Contains(host.FlatOutput, "SSL certificate problem");
    }

    [TestMethod]
    public async Task ACloneWhoseCheckoutFailed_Should_SayHowToFinishIt()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "clone", 128, "Cloning into 'Contoso'...\nerror: unable to create file src/Server/Contoso.Server.Api/AppSettings.json: Filename too long\nfatal: unable to checkout working tree\nwarning: Clone succeeded, but checkout failed.\nYou can inspect what was checked out with 'git status'\nand retry with 'git restore --source=HEAD :/'");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("setup", "https://gitlab.com/contoso/Contoso", "--yes"), host.Output);

        StringAssert.Contains(host.FlatOutput, "git restore --source=HEAD :/ bit setup");
    }

    [TestMethod]
    public async Task APrivateRepositoryWithoutASignInOrATerminal_Should_SayHowToSignInFirst()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        host.Runner.Executables["gh"] = "gh";
        host.Runner.On("git", "clone", 128, "fatal: could not read Username for 'https://github.com': terminal prompts disabled");
        host.Runner.On("gh", "auth status", 1, "You are not logged into any GitHub hosts.");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes"), host.Output);

        StringAssert.Contains(host.FlatOutput, "gh auth login --web gh auth setup-git bit setup https://github.com/contoso/Contoso");
    }

    [TestMethod]
    public async Task AnAddressOutsideGitHub_Should_BeClonedWithoutTheGitHubCli()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables["git"] = "git";
        ClonesProject(host, "Contoso");

        Assert.AreEqual(0, await host.RunAsync("setup", "git@gitlab.com:contoso/apps/Contoso.git", "--yes", "--no-run", "--no-browsers", "--no-open"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "gh"), Calls(host));
        Assert.IsTrue(Directory.Exists(Path.Combine(host.WorkingDirectory, "Contoso")));
    }

    [TestMethod]
    public async Task SetupInAFolderBitCantWriteTo_Should_CloneIntoSourceReposInTheHomeFolder()
    {
        if (Environment.UserName is "root")
            return;

        using var host = new TestHost();
        host.Runner.Executables["git"] = "git";
        ClonesProject(host, "Contoso");
        var expected = Path.Combine(host.Home, "source", "repos", "Contoso");
        int exitCode;

        using (DenyWrites(host.WorkingDirectory))
        {
            exitCode = await host.RunAsync("setup", "https://github.com/contoso/Contoso", "--yes", "--no-tools", "--no-run", "--no-build", "--no-open");
        }

        Assert.AreEqual(0, exitCode, host.Output);
        StringAssert.Contains(host.FlatOutput, expected);
        Assert.IsTrue(File.Exists(Path.Combine(expected, "Contoso.slnx")), host.Output);
    }

    [TestMethod]
    public async Task SetupWithSomethingThatOnlyLooksLikeAnAddress_Should_BeRefused()
    {
        using var host = new TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", "https://github.com/contoso/Contoso?tab=readme", "--yes"), host.Output);

        Assert.IsEmpty(host.Runner.Calls, Calls(host));
    }

    [TestMethod]
    public async Task SetupOutsideAProject_Should_SayItCanCloneOneFirst()
    {
        using var host = new TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", "--yes"), host.Output);
        Assert.IsEmpty(host.Runner.Calls, Calls(host));
    }

    [TestMethod]
    public async Task AMissingTemplate_Should_SkipTheProjectStepsInsteadOfFailingThem()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.On("dotnet", "new install", 1, "error: Bit.Boilerplate@0.0.0 could not be installed, the package does not exist.");

        var exitCode = await host.RunAsync("new", "Contoso", "--template-package", FakeTemplatePackage(host), "--yes", "--no-setup", "--no-git", "--no-trust");

        Assert.AreEqual(CliApp.ExitFailed, exitCode, host.Output);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "format" or "dnx"), Calls(host));
        StringAssert.Contains(host.FlatOutput, "the package does not exist");
        Assert.DoesNotContain("dotnet new install Bit.Boilerplate@", host.FlatOutput, "bit keeps the template in a folder of its own, where that command doesn't put it.");
    }

    [TestMethod]
    public async Task ALocalTemplatePackage_Should_BeInstalledOnceUntilItChanges()
    {
        using var host = new TestHost(HostOs.Linux);
        var package = FakeTemplatePackage(host);
        host.Runner.On("dotnet", "new install", spec =>
        {
            var arguments = spec.Arguments.ToList();
            var packages = Directory.CreateDirectory(Path.Combine(arguments[arguments.IndexOf("--debug:custom-hive") + 1], "packages")).FullName;
            File.Copy(arguments[2], Path.Combine(packages, Path.GetFileName(arguments[2])), overwrite: true);
            return new ProcessResult { ExitCode = 0 };
        });

        var source = new TemplateSource(host.Environment, host.Runner, host.Services.Http);
        var first = await source.EnsureInstalledAsync(null, package, null, CancellationToken.None);
        var again = await source.EnsureInstalledAsync(null, package, null, CancellationToken.None);
        File.SetLastWriteTimeUtc(package, File.GetLastWriteTimeUtc(package).AddMinutes(1));
        var changed = await source.EnsureInstalledAsync(null, package, null, CancellationToken.None);

        Assert.IsNotNull(first.Package);
        Assert.AreEqual(first.Package.HiveDirectory, again.Package?.HiveDirectory);
        Assert.AreNotEqual(first.Package.HiveDirectory, changed.Package?.HiveDirectory);
        Assert.AreEqual(2, host.Runner.Calls.Count(c => c.Arguments.Take(2).SequenceEqual(["new", "install"])), Calls(host));
    }

    [TestMethod]
    public async Task AnInterruptedTemplateDownload_Should_BeDownloadedAgain()
    {
        using var host = new TestHost(HostOs.Linux);
        var complete = FakeTemplatePackage(host);
        var packages = Directory.CreateDirectory(Path.Combine(host.Environment.BitDirectory, "templates", "10.7.0", "packages")).FullName;
        File.WriteAllBytes(Path.Combine(packages, "Bit.Boilerplate.10.7.0.nupkg"), [0x50, 0x4B, 0x03, 0x04]);
        host.Runner.On("dotnet", "new install", spec =>
        {
            var arguments = spec.Arguments.ToList();
            var hivePackages = Directory.CreateDirectory(Path.Combine(arguments[arguments.IndexOf("--debug:custom-hive") + 1], "packages")).FullName;
            File.Copy(complete, Path.Combine(hivePackages, "Bit.Boilerplate.10.7.0.nupkg"));
            return new ProcessResult { ExitCode = 0 };
        });

        var source = new TemplateSource(host.Environment, host.Runner, host.Services.Http);
        var (package, _) = await source.EnsureInstalledAsync("10.7.0", null, null, CancellationToken.None);
        var (again, _) = await source.EnsureInstalledAsync("10.7.0", null, null, CancellationToken.None);

        Assert.IsNotNull(TemplateSource.ReadManifest(package!.PackagePath), "A half-written package was taken as installed.");
        Assert.AreEqual(package.PackagePath, again?.PackagePath);
        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments.Take(2).SequenceEqual(["new", "install"])), Calls(host));
    }

    [TestMethod]
    public async Task ATemplateVersionThatIsntOne_Should_NeverBecomeAFolderPath()
    {
        using var host = new TestHost(HostOs.Linux);
        var outside = Directory.CreateDirectory(Path.Combine(host.Root, "outside")).FullName;
        File.WriteAllText(Path.Combine(outside, "keep.txt"), "mine");
        var version = Path.GetRelativePath(Path.Combine(host.Environment.BitDirectory, "templates"), outside);

        var (package, result) = await new TemplateSource(host.Environment, host.Runner, host.Services.Http).EnsureInstalledAsync(version, null, null, CancellationToken.None);

        Assert.IsNull(package);
        Assert.IsTrue(File.Exists(Path.Combine(outside, "keep.txt")));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task ATemplateAnOlderBitInstalled_Should_BeUsedWithoutDownloadingItAgain()
    {
        using var host = new TestHost(HostOs.Linux);
        var hive = Path.Combine(host.Environment.BitDirectory, "templates", "10.7.0");
        var installed = Path.Combine(Directory.CreateDirectory(Path.Combine(hive, "packages")).FullName, "Bit.Boilerplate.10.7.0.nupkg");
        File.Copy(FakeTemplatePackage(host), installed);
        File.WriteAllText(Path.Combine(hive, "packages.json"), $$"""{"Packages":[{"MountPointUri":{{System.Text.Json.JsonSerializer.Serialize(installed)}}}]}""");

        var (package, _) = await new TemplateSource(host.Environment, host.Runner, host.Services.Http).EnsureInstalledAsync("10.7.0", null, null, CancellationToken.None);

        Assert.AreEqual(installed, package?.PackagePath);
        Assert.IsEmpty(host.Runner.Calls, Calls(host));
    }

    [TestMethod]
    public async Task TwoBitsInstallingTheSameTemplate_Should_DownloadItOnce()
    {
        using var host = new TestHost(HostOs.Linux);
        var complete = FakeTemplatePackage(host);
        host.Runner.OnAsync("dotnet", "new install", async (spec, token) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(1), token);
            var arguments = spec.Arguments.ToList();
            var hivePackages = Directory.CreateDirectory(Path.Combine(arguments[arguments.IndexOf("--debug:custom-hive") + 1], "packages")).FullName;
            File.Copy(complete, Path.Combine(hivePackages, "Bit.Boilerplate.10.7.0.nupkg"));
            return new ProcessResult { ExitCode = 0 };
        });

        var results = await Task.WhenAll(
            Task.Run(() => new TemplateSource(host.Environment, host.Runner, host.Services.Http).EnsureInstalledAsync("10.7.0", null, null, CancellationToken.None)),
            Task.Run(() => new TemplateSource(host.Environment, host.Runner, host.Services.Http).EnsureInstalledAsync("10.7.0", null, null, CancellationToken.None)));

        Assert.IsTrue(results.All(r => r.Package is not null), Calls(host));
        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments.Take(2).SequenceEqual(["new", "install"])), Calls(host));
    }

    [TestMethod]
    public async Task ATemplateFolder_Should_BeInstalledFromTheFolderOnce()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = Directory.CreateDirectory(Path.Combine(host.Root, "src", "Boilerplate", "Bit.Boilerplate")).FullName;
        var config = Directory.CreateDirectory(Path.Combine(folder, ".template.config")).FullName;
        using (var resource = typeof(CliApp).Assembly.GetManifestResourceStream("Bit.Cli.template.json")!)
        using (var templateJson = File.Create(Path.Combine(config, "template.json")))
        {
            resource.CopyTo(templateJson);
        }

        File.WriteAllText(Path.Combine(folder, "global.json"), "{ \"sdk\": { \"version\": \"10.0.300\" } }");

        var source = new TemplateSource(host.Environment, host.Runner, host.Services.Http);
        var first = await source.EnsureInstalledAsync(null, folder, null, CancellationToken.None);
        var again = await source.EnsureInstalledAsync(null, folder, null, CancellationToken.None);

        Assert.IsNotNull(first.Package);
        Assert.AreEqual(first.Package.HiveDirectory, again.Package?.HiveDirectory);
        var install = host.Runner.Calls.Single(c => c.Arguments.Take(2).SequenceEqual(["new", "install"]));
        Assert.AreEqual(folder, install.Arguments[2]);
        Assert.IsNotNull(TemplateSource.ReadManifest(folder));
        StringAssert.Contains(TemplateSource.ReadEntry(folder, "Bit.Boilerplate/global.json"), "10.0.300");
    }

    [TestMethod]
    public async Task ATemplateVersionNuGetOrgDoesntServe_Should_ComeFromItsGitHubRelease()
    {
        using var host = new TestHost(HostOs.Linux);
        var release = new GitHubRelease(File.ReadAllBytes(FakeTemplatePackage(host)));
        host.Runner.On("dotnet", "new install", spec =>
        {
            var arguments = spec.Arguments.ToList();
            var packages = Directory.CreateDirectory(Path.Combine(arguments[arguments.IndexOf("--debug:custom-hive") + 1], "packages")).FullName;
            File.Copy(arguments[2], Path.Combine(packages, Path.GetFileName(arguments[2])));
            return new ProcessResult { ExitCode = 0 };
        });
        host.Runner.On("dotnet", "new install Bit.Boilerplate@10.7.0", 103, "Bit.Boilerplate@10.7.0 could not be installed, the package does not exist.");

        var (package, _) = await new TemplateSource(host.Environment, host.Runner, release).EnsureInstalledAsync("10.7.0", null, null, CancellationToken.None);

        Assert.AreEqual("https://github.com/bitfoundation/bitfabric/releases/download/v-10.7.0/Bit.Boilerplate.10.7.0.nupkg", release.Asked);
        Assert.IsTrue(package?.FromGitHubRelease, Calls(host));
        Assert.IsNotNull(TemplateSource.ReadManifest(package!.PackagePath));
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(host.Environment.BitDirectory, "templates"), "*.nupkg"), "The download was left behind.");
    }

    [TestMethod]
    public async Task ATemplateVersionNeitherNuGetOrgNorGitHubHas_Should_SayWhatNuGetOrgSaid()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.On("dotnet", "new install", 103, "Bit.Boilerplate@10.7.0 could not be installed, the package does not exist.");

        var (package, result) = await new TemplateSource(host.Environment, host.Runner, host.Services.Http).EnsureInstalledAsync("10.7.0", null, null, CancellationToken.None);

        Assert.IsNull(package);
        StringAssert.Contains(result.Output, "the package does not exist");
        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments.Take(2).SequenceEqual(["new", "install"])), Calls(host));
    }

    private static IDisposable DenyWrites(string directory) => OperatingSystem.IsWindows() ? DenyWindowsWrites(directory) : DenyUnixWrites(directory);

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static IDisposable DenyWindowsWrites(string directory)
    {
        var folder = new DirectoryInfo(directory);
        var security = folder.GetAccessControl();
        var denied = new System.Security.AccessControl.FileSystemAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User!, System.Security.AccessControl.FileSystemRights.CreateFiles | System.Security.AccessControl.FileSystemRights.CreateDirectories, System.Security.AccessControl.AccessControlType.Deny);
        security.AddAccessRule(denied);
        folder.SetAccessControl(security);

        return new Restore(() =>
        {
            security.RemoveAccessRule(denied);
            folder.SetAccessControl(security);
        });
    }

    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    private static IDisposable DenyUnixWrites(string directory)
    {
        var mode = File.GetUnixFileMode(directory);
        File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return new Restore(() => File.SetUnixFileMode(directory, mode));
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }

    internal static string FakeTemplatePackage(TestHost host)
    {
        var path = Path.Combine(host.Root, "Bit.Boilerplate.0.0.0.nupkg");

        using var resource = typeof(CliApp).Assembly.GetManifestResourceStream("Bit.Cli.template.json")!;
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);

        using (var nuspec = new StreamWriter(archive.CreateEntry("Bit.Boilerplate.nuspec").Open()))
        {
            nuspec.Write("<package><metadata><id>Bit.Boilerplate</id><version>0.0.0</version></metadata></package>");
        }

        using (var templateJson = archive.CreateEntry("content/Bit.Boilerplate/.template.config/template.json").Open())
        {
            resource.CopyTo(templateJson);
        }

        return path;
    }

    private static void GeneratesProjects(TestHost host)
    {
        host.Runner.On("dotnet", "new bit-bp", spec =>
        {
            var arguments = spec.Arguments.ToList();
            var name = arguments[arguments.IndexOf("--name") + 1];
            var directory = Directory.CreateDirectory(arguments[arguments.IndexOf("--output") + 1]).FullName;

            WriteProject(directory, name);

            return new ProcessResult { ExitCode = 0, Output = "The template \"bit Boilerplate\" was created successfully." };
        });
    }

    /// <summary>git clone, as the fake runner answers it: the project lands in the folder its last argument names.</summary>
    private static void ClonesProject(TestHost host, string name)
    {
        host.Runner.On("git", "clone", spec =>
        {
            WriteProject(spec.Arguments[^1], name);
            return new ProcessResult { ExitCode = 0, Output = $"Cloning into '{name}'..." };
        });
    }

    private static void WriteAppHost(string directory, string name)
    {
        var appHost = Directory.CreateDirectory(Path.Combine(directory, "src", "Server", $"{name}.Server.AppHost")).FullName;
        File.WriteAllText(Path.Combine(appHost, "Program.cs"), $"builder.AddProject(\"serverweb\", \"../{name}.Server.Web.csproj\");");
    }

    internal static void WriteProject(string directory, string name)
    {
        string[] web = [$"src/Client/{name}.Client.Core/{name}.Client.Core.csproj", $"src/Client/{name}.Client.Web/{name}.Client.Web.csproj", $"src/Server/{name}.Server.Api/{name}.Server.Api.csproj", $"src/Server/{name}.Server.Web/{name}.Server.Web.csproj", $"src/Tests/{name}.Tests.csproj", $"src/Workbench/{name}.Workbench.csproj", $"src/LandingPage/{name}.LandingPage.Client/{name}.LandingPage.Client.csproj", $"src/LandingPage/{name}.LandingPage.Server/{name}.LandingPage.Server.csproj"];
        string[] solution = [.. web, Platforms.MauiProject(name), Platforms.WindowsProject(name), Platforms.LinuxProject(name)];

        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, $"{name}.slnx"), $"<Solution>{string.Concat(solution.Select(p => $"<Project Path=\"{p}\" />"))}</Solution>");
        File.WriteAllText(Path.Combine(directory, $"{name}.Web.slnf"), System.Text.Json.JsonSerializer.Serialize(new { solution = new { path = $"{name}.slnx", projects = web.Select(p => p.Replace('/', '\\')) } }));
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(directory, "src", "Client", $"{name}.Client.Core")).FullName, $"{name}.Client.Core.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk.Razor\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(directory, "src", "Client", $"{name}.Client.Web")).FullName, $"{name}.Client.Web.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        Directory.CreateDirectory(Path.Combine(directory, "src", "Server", $"{name}.Server.Api"));
        File.WriteAllText(Path.Combine(directory, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.12" />
              </ItemGroup>
            </Project>
            """);
    }

    private static void AssertInOrder(TestHost host, string[] expected)
    {
        var calls = host.Runner.Calls.Select(c => string.Join(' ', c.Arguments)).ToList();
        var next = 0;

        foreach (var step in expected)
        {
            var found = calls.FindIndex(next, call => call.StartsWith(step, StringComparison.Ordinal));
            Assert.AreNotEqual(-1, found, $"'{step}' didn't run after the steps before it:{Environment.NewLine}{string.Join(Environment.NewLine, calls)}");
            next = found + 1;
        }
    }

    private static string Calls(TestHost host) => string.Join(Environment.NewLine, host.Runner.Calls.Select(c => c.CommandLine));

    private sealed class GitHubRelease(byte[] package) : HttpMessageHandler
    {
        public string? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(package) });
        }
    }
}
